// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json.Serialization;

namespace EnterpriseHse.Core.Models;

/// <summary>
/// Proactive leading indicators reported monthly per subcontractor (ISO 45001 / APEX-SOP-001 Section 4.3).
/// </summary>
public readonly record struct LeadingIndicatorRecord(
    [property: JsonPropertyName("audits")] int Audits = 0,
    [property: JsonPropertyName("training_hours")] double TrainingHours = 0.0,
    [property: JsonPropertyName("jsa_count")] int JsaCount = 0,
    [property: JsonPropertyName("safety_info_participants")] int SafetyInfoParticipants = 0,
    [property: JsonPropertyName("hazard_observations")] int HazardObservations = 0,
    [property: JsonPropertyName("near_misses")] int NearMisses = 0,
    [property: JsonPropertyName("safety_walks")] int SafetyWalks = 0
);
