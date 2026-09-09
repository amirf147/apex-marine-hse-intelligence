// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using EnterpriseHse.Core.Models;

namespace EnterpriseHse.Core.Calculations;

/// <summary>
/// Deterministic calculation engine for OSHA 1904, ISO 45001, and IOGP safety KPIs.
/// </summary>
public static class SafetyKpiCalculator
{
    public const double StandardOshaMultiplier = 200_000.0;
    public const double StandardIogpMultiplier = 1_000_000.0;

    /// <summary>
    /// Calculates Total Recordable Incident Frequency (TRI FREQ / TRIR).
    /// Formula: (TRI * Multiplier) / Working Hours.
    /// </summary>
    public static double CalculateTriFrequency(int totalRecordableIncidents, double hours, double multiplier = StandardOshaMultiplier)
    {
        if (hours <= 0.0) return 0.0;
        return Math.Round((totalRecordableIncidents * multiplier) / hours, 2);
    }

    /// <summary>
    /// Calculates Lost Time Incident Frequency (LTI FREQ / LTIF).
    /// Formula: (LTI Cases * Multiplier) / Working Hours.
    /// </summary>
    public static double CalculateLtiFrequency(int totalLostTimeCases, double hours, double multiplier = StandardOshaMultiplier)
    {
        if (hours <= 0.0) return 0.0;
        return Math.Round((totalLostTimeCases * multiplier) / hours, 2);
    }

    /// <summary>
    /// Calculates Severity Rate (SR).
    /// Formula: (Lost Workdays * Multiplier) / Working Hours.
    /// </summary>
    public static double CalculateSeverityRate(int sickLeaveDays, double hours, double multiplier = StandardOshaMultiplier)
    {
        if (hours <= 0.0) return 0.0;
        return Math.Round((sickLeaveDays * multiplier) / hours, 2);
    }
}
