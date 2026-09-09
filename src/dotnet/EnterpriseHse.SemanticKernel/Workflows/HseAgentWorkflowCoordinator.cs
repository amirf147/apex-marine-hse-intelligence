// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using EnterpriseHse.Core.Interfaces;
using EnterpriseHse.Core.Models;
using EnterpriseHse.SemanticKernel.Agents;
using EnterpriseHse.SemanticKernel.Plugins;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace EnterpriseHse.SemanticKernel.Workflows;

/// <summary>
/// Modernized Multi-Agent Workflow Coordinator using Microsoft Agent Framework (Microsoft.Agents.AI)
/// and Microsoft.Extensions.AI abstractions. Orchestrates the Intake -> Auditor -> Spreadsheet pipeline.
/// </summary>
public sealed class HseAgentWorkflowCoordinator : IHseAgentCoordinator
{
    private readonly IChatClient _chatClient;
    private readonly FieldIntakePlugin _intakePlugin;
    private readonly ComplianceRagPlugin _ragPlugin;
    private readonly SpreadsheetAutomationPlugin _spreadsheetPlugin;

    private readonly ChatClientAgent _intakeAgent;
    private readonly ChatClientAgent _complianceAgent;
    private readonly ChatClientAgent _spreadsheetAgent;

    public string EngineName => "Microsoft Agent Framework (MEAI)";
    public IChatClient ChatClient => _chatClient;
    public ChatClientAgent IntakeAgent => _intakeAgent;
    public ChatClientAgent ComplianceAgent => _complianceAgent;
    public ChatClientAgent SpreadsheetAgent => _spreadsheetAgent;

    public HseAgentWorkflowCoordinator(
        ISpreadsheetEngine sheetEngine,
        string? sopIndexPath = null,
        IChatClient? customChatClient = null
    )
        : this(sheetEngine, searchService: null, customChatClient: customChatClient, sopIndexPath: sopIndexPath)
    {
    }

    public HseAgentWorkflowCoordinator(
        ISpreadsheetEngine sheetEngine,
        ISopSearchService? searchService,
        IChatClient? customChatClient = null,
        string? sopIndexPath = null
    )
    {
        _chatClient = customChatClient ?? new MockChatClient();
        _intakePlugin = new FieldIntakePlugin();
        _ragPlugin = new ComplianceRagPlugin(sopIndexPath, searchService);
        _spreadsheetPlugin = new SpreadsheetAutomationPlugin(sheetEngine);

        _intakeAgent = ModernAgentFactory.CreateIntakeAgent(_chatClient, _intakePlugin);
        _complianceAgent = ModernAgentFactory.CreateComplianceAuditorAgent(_chatClient, _ragPlugin);
        _spreadsheetAgent = ModernAgentFactory.CreateSpreadsheetAgent(_chatClient, _spreadsheetPlugin);
    }

    /// <summary>
    /// Executes the multi-agent pipeline sequentially across Intake, Compliance RAG Audit, and Spreadsheet execution.
    /// </summary>
    public async Task<AuditReceipt> ProcessObservationAsync(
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
        // 1. Field Intake Agent Normalization
        var observation = _intakePlugin.ParseFieldNote(
            rawText: rawText,
            projectName: projectName,
            subcontractorName: subcontractorName,
            deckZone: deckZone,
            immediateAction: immediateAction
        );

        // 2. Subcontractor Worksheet Routing
        var targetTab = _spreadsheetPlugin.ResolveSubcontractorTab(observation.SubcontractorName);

        // 3. Regulatory Compliance & SOP Audit
        var validatedEvent = _ragPlugin.ClassifyObservation(
            observation: observation,
            targetTab: targetTab,
            yearIndex: yearIndex,
            monthIndex: monthIndex
        );

        // 4. Spreadsheet Automation Tool Execution
        var receipt = _spreadsheetPlugin.ApplyEvent(validatedEvent);

        return await Task.FromResult(receipt);
    }

    /// <summary>
    /// Synchronous convenience overload for backwards compatibility with CLI runners.
    /// </summary>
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
        return ProcessObservationAsync(
            rawText, projectName, subcontractorName, deckZone, immediateAction, yearIndex, monthIndex
        ).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Saves the mutated workbook and returns the file path.
    /// </summary>
    public string ExportWorkbook(string? outputPath = null)
    {
        return _spreadsheetPlugin.SaveWorkbookAndReceipt(outputPath);
    }
}
