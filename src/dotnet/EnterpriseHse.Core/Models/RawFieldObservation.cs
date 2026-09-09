// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json.Serialization;

namespace EnterpriseHse.Core.Models;

/// <summary>
/// Unstructured observation payload captured by field supervisors.
/// </summary>
public sealed record RawFieldObservation(
    [property: JsonPropertyName("observation_id")] string ObservationId,
    [property: JsonPropertyName("timestamp")] string Timestamp,
    [property: JsonPropertyName("project_name")] string ProjectName,
    [property: JsonPropertyName("subcontractor_name")] string SubcontractorName,
    [property: JsonPropertyName("raw_text")] string RawText,
    [property: JsonPropertyName("deck_zone")] string DeckZone = "",
    [property: JsonPropertyName("immediate_action")] string ImmediateAction = "",
    [property: JsonPropertyName("reported_by")] string ReportedBy = "Field Supervisor"
);
