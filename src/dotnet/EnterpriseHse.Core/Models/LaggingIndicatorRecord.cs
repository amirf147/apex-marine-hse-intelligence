// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json.Serialization;

namespace EnterpriseHse.Core.Models;

/// <summary>
/// Reactive lagging injury and incident metrics (ISO 45001 / OSHA 1904 / APEX-SOP-001 Section 4.4).
/// </summary>
public readonly record struct LaggingIndicatorRecord(
    [property: JsonPropertyName("first_aid")] int FirstAid = 0,
    [property: JsonPropertyName("medical_treatment")] int MedicalTreatment = 0,
    [property: JsonPropertyName("restricted_work")] int RestrictedWork = 0,
    [property: JsonPropertyName("lost_time_incidents")] int LostTimeIncidents = 0,
    [property: JsonPropertyName("permanent_total_disability")] int PermanentTotalDisability = 0,
    [property: JsonPropertyName("permanent_partial_disability")] int PermanentPartialDisability = 0,
    [property: JsonPropertyName("fatalities")] int Fatalities = 0,
    [property: JsonPropertyName("commuting_accidents")] int CommutingAccidents = 0,
    [property: JsonPropertyName("environmental_accidents")] int EnvironmentalAccidents = 0,
    [property: JsonPropertyName("sick_leave_days")] int SickLeaveDays = 0
)
{
    /// <summary>
    /// Total Recordable Incidents (TRI): MTI + RWC + LTI + PTD + PPD + Fatalities.
    /// Excludes First Aid.
    /// </summary>
    [JsonIgnore]
    public int TotalRecordableIncidents =>
        MedicalTreatment + RestrictedWork + LostTimeIncidents +
        PermanentTotalDisability + PermanentPartialDisability + Fatalities;

    /// <summary>
    /// Total cases resulting in lost workdays: LTI + PTD + PPD + Fatalities.
    /// </summary>
    [JsonIgnore]
    public int TotalLostTimeCases =>
        LostTimeIncidents + PermanentTotalDisability +
        PermanentPartialDisability + Fatalities;
}
