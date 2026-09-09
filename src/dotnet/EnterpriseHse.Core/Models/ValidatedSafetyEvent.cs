// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json.Serialization;
using EnterpriseHse.Core.Enums;

namespace EnterpriseHse.Core.Models;

/// <summary>
/// Verified safety event classification ready for deterministic spreadsheet insertion.
/// </summary>
public sealed record ValidatedSafetyEvent(
    [property: JsonPropertyName("event_id")] string EventId,
    [property: JsonPropertyName("observation_id")] string ObservationId,
    [property: JsonPropertyName("project_name")] string ProjectName,
    [property: JsonPropertyName("subcontractor_name")] string SubcontractorName,
    [property: JsonPropertyName("subcontractor_tab")] string SubcontractorTab,
    [property: JsonPropertyName("year_index")] int YearIndex,
    [property: JsonPropertyName("month_index")] int MonthIndex,
    [property: JsonPropertyName("category")] IndicatorCategory Category,
    [property: JsonPropertyName("kpi_field")] string KpiField,
    [property: JsonPropertyName("risk_severity")] RiskSeverity RiskSeverity,
    [property: JsonPropertyName("sop_clause_citation")] string SopClauseCitation,
    [property: JsonPropertyName("hierarchy_level")] HierarchyOfControls? HierarchyLevel = null,
    [property: JsonPropertyName("iso_standard_reference")] string IsoStandardReference = "ISO 45001:2018",
    [property: JsonPropertyName("audit_notes")] string AuditNotes = ""
);
