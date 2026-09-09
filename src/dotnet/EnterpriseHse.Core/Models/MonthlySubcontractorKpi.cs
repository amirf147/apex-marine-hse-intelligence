// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json.Serialization;

namespace EnterpriseHse.Core.Models;

/// <summary>
/// Monthly subcontractor KPI record with automated frequency and severity calculations.
/// </summary>
public sealed record MonthlySubcontractorKpi(
    [property: JsonPropertyName("project_name")] string ProjectName,
    [property: JsonPropertyName("subcontractor_name")] string SubcontractorName,
    [property: JsonPropertyName("subcontractor_tab")] string SubcontractorTab,
    [property: JsonPropertyName("year_index")] int YearIndex,
    [property: JsonPropertyName("month_index")] int MonthIndex,
    [property: JsonPropertyName("working_hours")] double WorkingHours,
    [property: JsonPropertyName("cumulative_hours")] double CumulativeHours = 0.0,
    [property: JsonPropertyName("multiplier")] double Multiplier = 200_000.0,
    [property: JsonPropertyName("leading")] LeadingIndicatorRecord Leading = default,
    [property: JsonPropertyName("lagging")] LaggingIndicatorRecord Lagging = default
)
{
    /// <summary>
    /// Effective hours used for frequency calculation.
    /// </summary>
    [JsonIgnore]
    public double EffectiveHours => CumulativeHours > 0.0 ? CumulativeHours : WorkingHours;

    /// <summary>
    /// Total Recordable Injury Frequency (TRI FREQ / TRIR).
    /// Formula: (TRI * Multiplier) / Hours.
    /// </summary>
    [JsonIgnore]
    public double TriFrequencyRate => EffectiveHours > 0.0
        ? Math.Round((Lagging.TotalRecordableIncidents * Multiplier) / EffectiveHours, 2)
        : 0.0;

    /// <summary>
    /// Lost Time Injury Frequency (LTI FREQ / LTIF).
    /// Formula: (LTI Cases * Multiplier) / Hours.
    /// </summary>
    [JsonIgnore]
    public double LtiFrequencyRate => EffectiveHours > 0.0
        ? Math.Round((Lagging.TotalLostTimeCases * Multiplier) / EffectiveHours, 2)
        : 0.0;

    /// <summary>
    /// Severity Rate.
    /// Formula: (Lost Workdays * Multiplier) / Hours.
    /// </summary>
    [JsonIgnore]
    public double SeverityRate => EffectiveHours > 0.0
        ? Math.Round((Lagging.SickLeaveDays * Multiplier) / EffectiveHours, 2)
        : 0.0;
}
