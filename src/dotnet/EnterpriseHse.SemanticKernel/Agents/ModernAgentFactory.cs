// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using EnterpriseHse.Core.Models;
using EnterpriseHse.SemanticKernel.Plugins;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace EnterpriseHse.SemanticKernel.Agents;

/// <summary>
/// Factory creating strongly typed Microsoft Agent Framework agents (ChatClientAgent)
/// with attached AIFunction tools for Intake, Regulatory Audit, and Spreadsheet Automation.
/// </summary>
public static class ModernAgentFactory
{
    public static ChatClientAgent CreateIntakeAgent(IChatClient chatClient, FieldIntakePlugin intakePlugin)
    {
        var parseTool = AIFunctionFactory.Create(
            (string rawText, string? projectName, string? subcontractorName, string? deckZone, string? immediateAction) =>
                intakePlugin.ParseFieldNote(rawText, projectName, subcontractorName, deckZone, immediateAction),
            name: "ParseFieldObservation",
            description: "Normalizes raw field supervisor notes into structured RawFieldObservation records."
        );

        var toolClient = new ChatClientBuilder(chatClient)
            .UseFunctionInvocation()
            .Build();

        return new ChatClientAgent(
            chatClient: toolClient,
            name: "IntakeAgent",
            description: "Normalizes unstructured field supervisor notes into validated domain records."
        );
    }

    public static ChatClientAgent CreateComplianceAuditorAgent(IChatClient chatClient, ComplianceRagPlugin ragPlugin)
    {
        var searchTool = AIFunctionFactory.Create(
            (string query, int limit) => ragPlugin.QuerySopClauses(query, limit > 0 ? limit : 3),
            name: "QuerySopClauses",
            description: "Queries the corporate SOP semantic knowledge substrate using BM25 and keyword search."
        );

        var classifyTool = AIFunctionFactory.Create(
            (RawFieldObservation observation, string targetTab, int yearIndex, int monthIndex) =>
                ragPlugin.ClassifyObservation(observation, targetTab, yearIndex, monthIndex),
            name: "ClassifySafetyEvent",
            description: "Audits safety observations against SOP APEX-SOP-001 and assigns ISO citations, indicator categories, and control tiers."
        );

        var toolClient = new ChatClientBuilder(chatClient)
            .UseFunctionInvocation()
            .Build();

        return new ChatClientAgent(
            chatClient: toolClient,
            name: "ComplianceAuditorAgent",
            description: "Queries corporate SOP clauses and assigns ISO 45001 citations."
        );
    }

    public static ChatClientAgent CreateSpreadsheetAgent(IChatClient chatClient, SpreadsheetAutomationPlugin spreadsheetPlugin)
    {
        var resolveTabTool = AIFunctionFactory.Create(
            (string subcontractorName) => spreadsheetPlugin.ResolveSubcontractorTab(subcontractorName),
            name: "ResolveSubcontractorTab",
            description: "Resolves the target worksheet tab (e.g. Sub 1 through Sub 25) from the subcontractor name."
        );

        var applyEventTool = AIFunctionFactory.Create(
            (ValidatedSafetyEvent safetyEvent) => spreadsheetPlugin.ApplyEvent(safetyEvent),
            name: "ApplySafetyEventToSpreadsheet",
            description: "Injects validated safety events into designated spreadsheet cells while strictly protecting native formula columns."
        );

        var toolClient = new ChatClientBuilder(chatClient)
            .UseFunctionInvocation()
            .Build();

        return new ChatClientAgent(
            chatClient: toolClient,
            name: "SpreadsheetToolAgent",
            description: "Executes deterministic workbook updates and produces SHA-256 audit receipts."
        );
    }
}
