// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using EnterpriseHse.Core.Calculations;
using EnterpriseHse.Core.Models;
using FluentAssertions;
using Xunit;

namespace EnterpriseHse.Tests.Engine;

public class SafetyKpiCalculatorTests
{
    [Fact]
    public void CalculateTriFrequency_WithValidHours_ComputesAccurateRate()
    {
        // 1 TRI incident over 25,000 hours normalized to 200,000 hours
        // Rate = (1 * 200,000) / 25,000 = 8.0
        var rate = SafetyKpiCalculator.CalculateTriFrequency(1, 25_000.0);
        rate.Should().Be(8.0);
    }

    [Fact]
    public void CalculateTriFrequency_WithZeroHours_ReturnsZeroSafely()
    {
        var rate = SafetyKpiCalculator.CalculateTriFrequency(2, 0.0);
        rate.Should().Be(0.0);
    }

    [Fact]
    public void MonthlySubcontractorKpi_CalculatesRatesDeterministically()
    {
        var kpi = new MonthlySubcontractorKpi(
            ProjectName: "Test Project",
            SubcontractorName: "Subcontractor Alpha",
            SubcontractorTab: "Sub 1",
            YearIndex: 1,
            MonthIndex: 1,
            WorkingHours: 50_000.0,
            Leading: new LeadingIndicatorRecord(Audits: 2, HazardObservations: 10, NearMisses: 3),
            Lagging: new LaggingIndicatorRecord(FirstAid: 3, MedicalTreatment: 1, LostTimeIncidents: 1, SickLeaveDays: 14)
        );

        // First Aid (3) excluded from TRI; MedicalTreatment (1) + LTI (1) = 2
        kpi.Lagging.TotalRecordableIncidents.Should().Be(2);
        kpi.Lagging.TotalLostTimeCases.Should().Be(1);

        // TRI FREQ = (2 * 200,000) / 50,000 = 8.0
        kpi.TriFrequencyRate.Should().Be(8.0);

        // LTI FREQ = (1 * 200,000) / 50,000 = 4.0
        kpi.LtiFrequencyRate.Should().Be(4.0);

        // Severity Rate = (14 * 200,000) / 50,000 = 56.0
        kpi.SeverityRate.Should().Be(56.0);
    }
}
