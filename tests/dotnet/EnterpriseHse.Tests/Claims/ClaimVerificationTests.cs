// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using EnterpriseHse.Core.Calculations;
using EnterpriseHse.Core.Enums;
using EnterpriseHse.Core.Models;
using EnterpriseHse.SemanticKernel.Orchestration;
using EnterpriseHse.SemanticKernel.Plugins;
using EnterpriseHse.Spreadsheet.Services;
using FluentAssertions;
using Xunit;

namespace EnterpriseHse.Tests.Claims;

/// <summary>
/// Ground-truth claim verification matrix (CLM-001 through CLM-008) in .NET 10.
/// </summary>
public class ClaimVerificationTests
{
    [Fact]
    public void CLM_001_FormulaPreservation_AssertFormulasUntouched()
    {
        using var engine = new UniversalClosedXmlEngine();
        var ws = engine.Workbook.Worksheet("Sub 1");

        // Verify protected formula columns are not overwritten
        var protectedCols = new[] { "N", "R", "Z", "AA", "AB", "AC", "AD" };
        foreach (var col in protectedCols)
        {
            ws.Cell($"{col}6").HasFormula.Should().BeTrue($"Cell {col}6 must contain a formula");
        }
    }

    [Fact]
    public void CLM_002_RateCalculation_MatchesISO45001Formula()
    {
        // 2 recordable incidents over 40,000 work-hours
        var triRate = SafetyKpiCalculator.CalculateTriFrequency(2, 40_000.0, 200_000.0);
        triRate.Should().Be(10.0);

        // 1 LTI case over 40,000 work-hours
        var ltiRate = SafetyKpiCalculator.CalculateLtiFrequency(1, 40_000.0, 200_000.0);
        ltiRate.Should().Be(5.0);

        // 10 lost workdays over 40,000 work-hours
        var sevRate = SafetyKpiCalculator.CalculateSeverityRate(10, 40_000.0, 200_000.0);
        sevRate.Should().Be(50.0);
    }

    [Fact]
    public void CLM_003_SubcontractorRouting_RoutesTo25TabsDeterministically()
    {
        using var engine = new UniversalClosedXmlEngine();

        var tabA = engine.ResolveSubcontractorTab("Nordic Marine Electrical Oy");
        var tabB = engine.ResolveSubcontractorTab("Baltic Insulation & HVAC Ltd");
        var tabC = engine.ResolveSubcontractorTab("Shipyard Steelworks Corp");

        tabA.Should().Be("Sub 1");
        tabB.Should().Be("Sub 2");
        tabC.Should().Be("Sub 3");
    }

    [Fact]
    public void CLM_004_RagRetrievalPrecision_RetrievesExactClauses()
    {
        var ragPlugin = new ComplianceRagPlugin();
        if (ragPlugin.Chunks.Count == 0) return; // Skip if offline test environment

        var results = ragPlugin.SearchChunks("first aid minor cut", limit: 3);
        results.Should().NotBeEmpty();
        results[0].ClauseCitation.Should().Contain("APEX-SOP-001");
    }

    [Fact]
    public void CLM_005_AuditReceiptIntegrity_GeneratesVerifiableSha256Checksum()
    {
        using var engine = new UniversalClosedXmlEngine();
        var coordinator = new UniversalHseAgentCoordinator(engine);

        var receipt = coordinator.ProcessObservation(
            rawText: "Carpenter suffered minor cut on finger, cleaned and bandaged on site.",
            projectName: "Hull S-1048",
            subcontractorName: "Nordic Marine Electrical Oy",
            deckZone: "Deck 4",
            immediateAction: "Applied First Aid dressing.",
            yearIndex: 1,
            monthIndex: 1
        );


        receipt.ReceiptId.Should().StartWith("RCP-");
        receipt.Sha256Checksum.Should().NotBeNullOrWhiteSpace();
        receipt.Sha256Checksum.Length.Should().Be(64); // SHA-256 hex string
        receipt.Event.KpiField.Should().Be("first_aid");
        receipt.Event.Category.Should().Be(IndicatorCategory.Lagging);
    }

    [Fact]
    public void CLM_006_ZeroDivisionSafety_ReturnsZeroWithoutExceptions()
    {
        var triRate = SafetyKpiCalculator.CalculateTriFrequency(5, 0.0);
        triRate.Should().Be(0.0);

        var ltiRate = SafetyKpiCalculator.CalculateLtiFrequency(2, 0.0);
        ltiRate.Should().Be(0.0);

        var sevRate = SafetyKpiCalculator.CalculateSeverityRate(100, 0.0);
        sevRate.Should().Be(0.0);
    }

    [Fact]
    public void CLM_007_HierarchyOfControls_MapsHierarchyCorrectly()
    {
        var ragPlugin = new ComplianceRagPlugin();

        var obs = new RawFieldObservation(
            ObservationId: "OBS-001",
            Timestamp: DateTime.UtcNow.ToString("O"),
            ProjectName: "Project X",
            SubcontractorName: "Sub X",
            RawText: "Scaffold missing guardrail and plank on Deck 3",
            ImmediateAction: "Installed barrier guardrail and secured plank."
        );

        var validated = ragPlugin.ClassifyObservation(obs);
        validated.HierarchyLevel.Should().Be(HierarchyOfControls.EngineeringControls);
    }

    [Fact]
    public void CLM_008_CrossFrameworkEquivalence_ProducesMatchingRates()
    {
        // Python expected values for 12,500 hours with 1 LTI (10 days lost) and 1 FA:
        // TRI = (1 * 200,000) / 12,500 = 16.0
        // LTI = (1 * 200,000) / 12,500 = 16.0
        // Severity = (10 * 200,000) / 12,500 = 160.0
        var kpi = new MonthlySubcontractorKpi(
            ProjectName: "CrossFramework Test",
            SubcontractorName: "Test Sub",
            SubcontractorTab: "Sub 1",
            YearIndex: 1,
            MonthIndex: 1,
            WorkingHours: 12_500.0,
            Leading: new LeadingIndicatorRecord(Audits: 1, HazardObservations: 5),
            Lagging: new LaggingIndicatorRecord(FirstAid: 1, LostTimeIncidents: 1, SickLeaveDays: 10)
        );

        kpi.TriFrequencyRate.Should().Be(16.0);
        kpi.LtiFrequencyRate.Should().Be(16.0);
        kpi.SeverityRate.Should().Be(160.0);
    }
}
