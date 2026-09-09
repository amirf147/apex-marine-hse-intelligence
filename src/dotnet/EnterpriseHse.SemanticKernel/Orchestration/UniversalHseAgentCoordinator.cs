// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using EnterpriseHse.Core.Interfaces;
using EnterpriseHse.Core.Models;
using EnterpriseHse.SemanticKernel.Plugins;
using Microsoft.SemanticKernel;

namespace EnterpriseHse.SemanticKernel.Orchestration;

/// <summary>
/// Universal coordinator managing Semantic Kernel multi-agent pipeline:
/// Intake -> Regulatory Auditor (RAG) -> Spreadsheet Automation.
/// </summary>
public sealed class UniversalHseAgentCoordinator : IHseAgentCoordinator
{
    private readonly Kernel _kernel;
    private readonly FieldIntakePlugin _intakePlugin;
    private readonly ComplianceRagPlugin _ragPlugin;
    private readonly SpreadsheetAutomationPlugin _spreadsheetPlugin;

    public string EngineName => "Semantic Kernel 1.x";
    public Kernel Kernel => _kernel;
    public FieldIntakePlugin IntakePlugin => _intakePlugin;
    public ComplianceRagPlugin RagPlugin => _ragPlugin;
    public SpreadsheetAutomationPlugin SpreadsheetPlugin => _spreadsheetPlugin;

    public UniversalHseAgentCoordinator(ISpreadsheetEngine sheetEngine, string? sopIndexPath = null)
    {
        _intakePlugin = new FieldIntakePlugin();
        _ragPlugin = new ComplianceRagPlugin(sopIndexPath);
        _spreadsheetPlugin = new SpreadsheetAutomationPlugin(sheetEngine);

        var builder = Kernel.CreateBuilder();
        builder.Plugins.AddFromObject(_intakePlugin, "FieldIntake");
        builder.Plugins.AddFromObject(_ragPlugin, "ComplianceRag");
        builder.Plugins.AddFromObject(_spreadsheetPlugin, "SpreadsheetAutomation");

        _kernel = builder.Build();
    }

    public AuditReceipt ProcessObservation(
        string rawText,
        string? projectName = null,
        string? subcontractorName = null,
        string? deckZone = null,
        string? immediateAction = null,
        int yearIndex = 1,
        int monthIndex = 1
    )
    {
        // 1. Intake Normalization
        var observation = _intakePlugin.ParseFieldNote(
            rawText: rawText,
            projectName: projectName,
            subcontractorName: subcontractorName,
            deckZone: deckZone,
            immediateAction: immediateAction
        );

        // 2. Tab Routing
        var targetTab = _spreadsheetPlugin.ResolveSubcontractorTab(observation.SubcontractorName);

        // 3. Compliance RAG Validation
        var validatedEvent = _ragPlugin.ClassifyObservation(
            observation: observation,
            targetTab: targetTab,
            yearIndex: yearIndex,
            monthIndex: monthIndex
        );

        // 4. Spreadsheet Execution & Audit Receipt
        var receipt = _spreadsheetPlugin.ApplyEvent(validatedEvent);
        return receipt;
    }

    public Task<AuditReceipt> ProcessObservationAsync(
        string rawText,
        string? projectName = null,
        string? subcontractorName = null,
        string? deckZone = null,
        string? immediateAction = null,
        int yearIndex = 1,
        int monthIndex = 1,
        CancellationToken cancellationToken = default
    )
    {
        return Task.FromResult(ProcessObservation(
            rawText,
            projectName,
            subcontractorName,
            deckZone,
            immediateAction,
            yearIndex,
            monthIndex
        ));
    }

    public string ExportWorkbook(string? outputPath = null)
    {
        return _spreadsheetPlugin.SaveWorkbookAndReceipt(outputPath);
    }
}
