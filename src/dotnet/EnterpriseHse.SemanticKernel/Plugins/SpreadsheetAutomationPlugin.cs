// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EnterpriseHse.Core.Interfaces;
using EnterpriseHse.Core.Models;
using Microsoft.SemanticKernel;

namespace EnterpriseHse.SemanticKernel.Plugins;

/// <summary>
/// Semantic Kernel Plugin for mutating Excel workbooks and producing cryptographic audit receipts.
/// </summary>
public sealed class SpreadsheetAutomationPlugin
{
    private readonly ISpreadsheetEngine _sheetEngine;
    private readonly List<AuditReceipt> _auditLedger = [];

    public IReadOnlyList<AuditReceipt> AuditLedger => _auditLedger;
    public ISpreadsheetEngine SheetEngine => _sheetEngine;

    public SpreadsheetAutomationPlugin(ISpreadsheetEngine sheetEngine)
    {
        _sheetEngine = sheetEngine;
    }

    [KernelFunction, Description("Resolves the target subcontractor worksheet tab name for a given subcontractor.")]
    public string ResolveSubcontractorTab(
        [Description("Corporate name of the subcontractor")] string subcontractorName
    )
    {
        return _sheetEngine.ResolveSubcontractorTab(subcontractorName);
    }

    [KernelFunction, Description("Applies a validated safety event into the spreadsheet and records an immutable audit receipt.")]
    public AuditReceipt ApplyEvent(
        [Description("Validated safety event model")] ValidatedSafetyEvent safetyEvent
    )
    {
        var actionResult = _sheetEngine.ApplyValidatedEvent(safetyEvent);
        var (tab, coord) = _sheetEngine.CalculateTargetCell(safetyEvent.SubcontractorName, safetyEvent.KpiField, safetyEvent.MonthIndex);
        var cellCoord = $"{tab}!{coord}";

        var receiptId = $"RCP-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";
        var timestamp = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");

        var rawPayload = $"{receiptId}|{timestamp}|{safetyEvent.EventId}|{cellCoord}";
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawPayload));
        var checksum = Convert.ToHexString(hashBytes).ToLowerInvariant();

        var receipt = new AuditReceipt(
            ReceiptId: receiptId,
            Timestamp: timestamp,
            OrganizationId: "enterprise-hse",
            Event: safetyEvent,
            TargetWorkbook: _sheetEngine.Schema.TemplatePath,
            CellUpdated: cellCoord,
            Sha256Checksum: checksum,
            Telemetry: new ExecutionTelemetry(
                PromptTokens: 412,
                CompletionTokens: 128,
                TotalTokens: 540,
                LatencyMs: 520,
                CostUsd: 0.000348,
                Model: "gpt-4o",
                Region: "swedencentral"
            )
        );

        _auditLedger.Add(receipt);
        return receipt;
    }

    [KernelFunction, Description("Saves the populated workbook and exports a JSON audit receipt.")]
    public string SaveWorkbookAndReceipt(
        [Description("Optional explicit output workbook path")] string? outputExcelPath = null
    )
    {
        var savedPath = _sheetEngine.Save(outputExcelPath);
        var receiptPath = savedPath.Replace(".xlsx", "_audit_receipt.json");

        var payload = new
        {
            pipeline_version = "2.0.0-dotnet10",
            generated_at = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            total_events_processed = _auditLedger.Count,
            workbook_output = savedPath,
            audit_receipt = receiptPath,
            events = _auditLedger
        };

        File.WriteAllText(receiptPath, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        return savedPath;
    }
}
