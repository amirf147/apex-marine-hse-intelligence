// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Diagnostics;
using System.Text.Json;
using EnterpriseHse.Cloud.Telemetry;
using EnterpriseHse.Core.Interfaces;
using EnterpriseHse.Core.Models;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace EnterpriseHse.Functions.Functions;

public sealed class HseObservationQueueTrigger
{
    private readonly IHseAgentCoordinator _coordinator;
    private readonly ISpreadsheetEngine _sheetEngine;
    private readonly IWorkbookRepository _blobRepository;
    private readonly ILogger<HseObservationQueueTrigger> _logger;

    public HseObservationQueueTrigger(
        IHseAgentCoordinator coordinator,
        ISpreadsheetEngine sheetEngine,
        IWorkbookRepository blobRepository,
        ILogger<HseObservationQueueTrigger> logger
    )
    {
        _coordinator = coordinator;
        _sheetEngine = sheetEngine;
        _blobRepository = blobRepository;
        _logger = logger;
    }

    [Function("HseObservationQueueTrigger")]
    public async Task Run(
        [QueueTrigger("hse-observations", Connection = "AzureWebJobsStorage")] string queueMessage,
        CancellationToken cancellationToken
    )
    {
        using var activity = HseTelemetrySource.Source.StartActivity("QueueIngestion.ProcessObservation");
        _logger.LogInformation("Processing safety observation from queue 'hse-observations'...");

        string rawText = queueMessage;
        string? projectName = "Hull S-1048 Modular Outfitting";
        string? subcontractorName = "Sub 2";
        string? deckZone = "Deck 5";
        string? immediateAction = null;
        int monthIndex = DateTime.UtcNow.Month;

        try
        {
            using var doc = JsonDocument.Parse(queueMessage);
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
            // Message is plain string text, proceed with defaults
            _logger.LogDebug("Queue message is plain text payload.");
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

        try
        {
            var workbookBytes = _sheetEngine.SaveToBytes();
            var reportBlobName = $"APEX-SOP-001_KPI_Report_{receipt.ReceiptId}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.xlsx";
            var workbookUri = await _blobRepository.SaveReportBytesAsync(workbookBytes, reportBlobName, cancellationToken: cancellationToken);

            var receiptBlobName = $"{receipt.ReceiptId}_audit_receipt.json";
            var receiptUri = await _blobRepository.SaveReceiptAsync(receipt, receiptBlobName, cancellationToken: cancellationToken);

            _logger.LogInformation(
                "Persisted workbook report to {WorkbookUri} and audit receipt to {ReceiptUri}",
                workbookUri,
                receiptUri
            );
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to persist workbook or receipt to blob storage.");
        }

        _logger.LogInformation(
            "Successfully audited Event {EventId}: Category={Category}, Cell={Cell}, SHA256={Checksum}",
            receipt.Event.EventId,
            receipt.Event.Category,
            receipt.CellUpdated,
            receipt.Sha256Checksum[..16]
        );
    }
}
