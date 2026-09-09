// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Diagnostics;

namespace EnterpriseHse.Cloud.Telemetry;

/// <summary>
/// OpenTelemetry ActivitySource and telemetry instrumentation for the HSE multi-agent pipeline.
/// </summary>
public static class HseTelemetrySource
{
    public const string ActivitySourceName = "EnterpriseHse.Intelligence";
    public const string ActivitySourceVersion = "3.0.0";

    public static readonly ActivitySource Source = new(ActivitySourceName, ActivitySourceVersion);

    public static Activity? StartIntakeSpan(string observationId, string projectName)
    {
        var activity = Source.StartActivity("HSE.Agent.FieldIntake", ActivityKind.Internal);
        activity?.SetTag("hse.observation.id", observationId);
        activity?.SetTag("hse.project.name", projectName);
        return activity;
    }

    public static Activity? StartRagSpan(string queryText, int topK)
    {
        var activity = Source.StartActivity("HSE.RAG.SopRetrieval", ActivityKind.Client);
        activity?.SetTag("hse.rag.query", queryText);
        activity?.SetTag("hse.rag.top_k", topK);
        return activity;
    }

    public static Activity? StartSpreadsheetSpan(string worksheetTab, string cellCoord, string kpiField)
    {
        var activity = Source.StartActivity("HSE.Spreadsheet.ClosedXmlMutation", ActivityKind.Internal);
        activity?.SetTag("hse.spreadsheet.tab", worksheetTab);
        activity?.SetTag("hse.spreadsheet.cell", cellCoord);
        activity?.SetTag("hse.spreadsheet.kpi_field", kpiField);
        return activity;
    }

    public static Activity? StartAuditSignatureSpan(string sha256Signature)
    {
        var activity = Source.StartActivity("HSE.Audit.LedgerEmission", ActivityKind.Internal);
        activity?.SetTag("hse.audit.sha256", sha256Signature);
        return activity;
    }
}
