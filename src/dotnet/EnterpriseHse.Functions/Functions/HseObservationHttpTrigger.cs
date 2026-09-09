// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Net;
using System.Text.Json;
using EnterpriseHse.Cloud.Telemetry;
using EnterpriseHse.Core.Interfaces;
using EnterpriseHse.Core.Models;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Logging;

namespace EnterpriseHse.Functions.Functions;

public sealed class HseObservationHttpTrigger
{
    private readonly IHseAgentCoordinator _coordinator;
    private readonly ISpreadsheetEngine _sheetEngine;
    private readonly IWorkbookRepository _blobRepository;
    private readonly IAiUsageAndQuotaLedger _ledger;
    private readonly ILogger<HseObservationHttpTrigger> _logger;

    public HseObservationHttpTrigger(
        IHseAgentCoordinator coordinator,
        ISpreadsheetEngine sheetEngine,
        IWorkbookRepository blobRepository,
        IAiUsageAndQuotaLedger ledger,
        ILogger<HseObservationHttpTrigger> logger
    )
    {
        _coordinator = coordinator;
        _sheetEngine = sheetEngine;
        _blobRepository = blobRepository;
        _ledger = ledger;
        _logger = logger;
    }

    [Function("HseObservationHttpTrigger")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "observations/ingest")] HttpRequestData req,
        CancellationToken cancellationToken
    )
    {
        using var activity = HseTelemetrySource.Source.StartActivity("HttpIngestion.ProcessObservation");
        using var agentScope = EnterpriseHse.SemanticKernel.Telemetry.AgentCallingContext.BeginScope("WorkflowCoordinator");
        _logger.LogInformation("HTTP API observation ingestion triggered.");

        string requestBody = await new StreamReader(req.Body).ReadToEndAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(requestBody))
        {
            var badResponse = req.CreateResponse(HttpStatusCode.BadRequest);
            await badResponse.WriteStringAsync("Request body cannot be empty.", cancellationToken);
            return badResponse;
        }

        string rawText = requestBody;
        string? projectName = "Hull S-1048 Modular Outfitting";
        string? subcontractorName = "Sub 2";
        string? deckZone = "Deck 5";
        string? immediateAction = null;
        int monthIndex = DateTime.UtcNow.Month;

        try
        {
            using var doc = JsonDocument.Parse(requestBody);
            var root = doc.RootElement;
            if (root.TryGetProperty("rawText", out var rt)) rawText = rt.GetString() ?? rawText;
            if (root.TryGetProperty("projectName", out var pn)) projectName = pn.GetString();
            if (root.TryGetProperty("subcontractorName", out var sn)) subcontractorName = sn.GetString();
            if (root.TryGetProperty("deckZone", out var dz)) deckZone = dz.GetString();
            if (root.TryGetProperty("immediateAction", out var ia)) immediateAction = ia.GetString();
            if (root.TryGetProperty("monthIndex", out var mi)) monthIndex = mi.GetInt32();
        }
        catch (JsonException)
        {
            // Plain text body
        }

        var receipt = await _coordinator.ProcessObservationAsync(
            rawText: rawText,
            projectName: projectName,
            subcontractorName: subcontractorName,
            deckZone: deckZone,
            immediateAction: immediateAction,
            monthIndex: monthIndex,
            cancellationToken: cancellationToken
        );

        using var span = HseTelemetrySource.StartAuditSignatureSpan(receipt.Sha256Checksum);

        // Cloud Persistence: Upload modified workbook & cryptographic receipt to Azure Blob Storage
        string? workbookBlobUri = null;
        string? receiptBlobUri = null;
        try
        {
            var workbookBytes = _sheetEngine.SaveToBytes();
            var reportBlobName = $"APEX-SOP-001_KPI_Report_{receipt.ReceiptId}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.xlsx";
            workbookBlobUri = await _blobRepository.SaveReportBytesAsync(workbookBytes, reportBlobName, cancellationToken: cancellationToken);

            var receiptBlobName = $"{receipt.ReceiptId}_audit_receipt.json";
            receiptBlobUri = await _blobRepository.SaveReceiptAsync(receipt, receiptBlobName, cancellationToken: cancellationToken);
            _logger.LogInformation("Persisted workbook to {WorkbookUri} and receipt to {ReceiptUri}", workbookBlobUri, receiptBlobUri);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to persist workbook or receipt to cloud blob storage; proceeding with receipt return.");
        }

        var response = req.CreateResponse(HttpStatusCode.OK);
        response.Headers.Add("Content-Type", "application/json; charset=utf-8");
        if (!string.IsNullOrWhiteSpace(workbookBlobUri))
        {
            response.Headers.Add("X-Workbook-Blob-Uri", workbookBlobUri);
        }
        if (!string.IsNullOrWhiteSpace(receiptBlobUri))
        {
            response.Headers.Add("X-Receipt-Blob-Uri", receiptBlobUri);
        }

        var quotaStatus = _ledger.GetQuotaStatus();
        response.Headers.Add("X-LLM-Quota-Status", quotaStatus.Status);
        response.Headers.Add("X-LLM-Remaining-Tokens", quotaStatus.RemainingTokens.ToString());
        response.Headers.Add("X-LLM-Remaining-Requests", quotaStatus.RemainingRequests.ToString());

        await response.WriteStringAsync(JsonSerializer.Serialize(receipt), cancellationToken);

        return response;
    }
}
