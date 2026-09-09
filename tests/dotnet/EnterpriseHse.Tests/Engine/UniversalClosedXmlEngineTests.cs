// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using EnterpriseHse.Core.Enums;
using EnterpriseHse.Core.Models;
using EnterpriseHse.Spreadsheet.Services;
using FluentAssertions;
using Xunit;

namespace EnterpriseHse.Tests.Engine;

public class UniversalClosedXmlEngineTests
{
    [Fact]
    public void Engine_InitializesAndDiscoversSubcontractors()
    {
        using var engine = new UniversalClosedXmlEngine();

        engine.Workbook.Worksheets.Contains("Cover sheet").Should().BeTrue();
        engine.Workbook.Worksheets.Contains("SUMMARY").Should().BeTrue();
        engine.Workbook.Worksheets.Contains("Sub 1").Should().BeTrue();
        engine.Workbook.Worksheets.Contains("Sub25").Should().BeTrue();
    }

    [Fact]
    public void ResolveSubcontractorTab_AllocatesDeterministicTabs()
    {
        using var engine = new UniversalClosedXmlEngine();

        var tab1 = engine.ResolveSubcontractorTab("Nordic Marine Electrical Oy");
        tab1.Should().Be("Sub 1");

        var tab2 = engine.ResolveSubcontractorTab("Baltic Insulation & HVAC Ltd");
        tab2.Should().Be("Sub 2");

        var tab1Repeat = engine.ResolveSubcontractorTab("Nordic Marine Electrical Oy");
        tab1Repeat.Should().Be("Sub 1");
    }

    [Fact]
    public void WriteMonthlyKpi_PreservesFormulasInClosedXml()
    {
        using var engine = new UniversalClosedXmlEngine();
        var ws = engine.Workbook.Worksheet("Sub 1");

        // Assert formula exists in initial sheet
        var initialFormulaN = ws.Cell("N6").FormulaA1;
        initialFormulaN.Should().NotBeNullOrWhiteSpace();

        var kpi = new MonthlySubcontractorKpi(
            ProjectName: "Hull S-1048",
            SubcontractorName: "Nordic Marine Electrical Oy",
            SubcontractorTab: "Sub 1",
            YearIndex: 1,
            MonthIndex: 1,
            WorkingHours: 12500.0,
            Leading: new LeadingIndicatorRecord(Audits: 1, HazardObservations: 8, NearMisses: 2),
            Lagging: new LaggingIndicatorRecord(FirstAid: 1, MedicalTreatment: 0, LostTimeIncidents: 0)
        );

        engine.WriteMonthlyKpi(kpi);

        // Verify data was written
        ws.Cell("M6").GetDouble().Should().Be(12500.0);
        ws.Cell("E6").GetDouble().Should().Be(1.0);
        ws.Cell("I6").GetDouble().Should().Be(8.0);
        ws.Cell("J6").GetDouble().Should().Be(2.0);
        ws.Cell("O6").GetDouble().Should().Be(1.0);

        // Verify formulas remain intact
        ws.Cell("N6").HasFormula.Should().BeTrue();
        ws.Cell("R6").HasFormula.Should().BeTrue();
        ws.Cell("Z6").HasFormula.Should().BeTrue();
        ws.Cell("AA6").HasFormula.Should().BeTrue();
        ws.Cell("AB6").HasFormula.Should().BeTrue();
    }
}
