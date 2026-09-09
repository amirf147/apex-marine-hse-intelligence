// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using ClosedXML.Excel;
using EnterpriseHse.Core.Enums;
using EnterpriseHse.Core.Models;
using EnterpriseHse.Spreadsheet.Services;
using FluentAssertions;
using Xunit;

namespace EnterpriseHse.Tests.Dynamic;

/// <summary>
/// Proves universal modularity: UniversalClosedXmlEngine successfully populates
/// an arbitrary custom company template schema without code modifications.
/// </summary>
public class CustomSyntheticTemplateTests
{
    [Fact]
    public void Engine_PopulatesCustomSyntheticWorkbook_WithZeroBrandingLockIn()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        var tempWorkbookPath = Path.Combine(tempDir, "Generic_Safety_Log.xlsx");

        // 1. Create a dynamic custom Excel workbook
        using (var wb = new XLWorkbook())
        {
            var ws = wb.AddWorksheet("Site_Safety_Summary");
            ws.Cell("A6").Value = "January";
            ws.Cell("B6").Value = 0; // Working Hours
            ws.Cell("D6").Value = 0; // Audits
            ws.Cell("E6").Value = 0; // Hazard Observations
            ws.Cell("C6").FormulaA1 = "=SUM(D6:E6)"; // Formula
            wb.SaveAs(tempWorkbookPath);
        }

        // 2. Define dynamic template schema for a different enterprise
        var customSchema = new SpreadsheetTemplateSchema(
            SchemaVersion: "1.0",
            TemplateName: "Universal Manufacturing Safety Log",
            TemplatePath: tempWorkbookPath,
            MonthRowOffset: 6,
            SheetRoutingMode: "single_sheet",
            SheetNames: ["Site_Safety_Summary"],
            ColumnMapping: new Dictionary<string, string>
            {
                ["working_hours"] = "B",
                ["audits"] = "D",
                ["hazard_observations"] = "E"
            },
            ProtectedFormulaColumns: ["C"]
        );

        // 3. Initialize engine with dynamic schema
        using (var engine = new UniversalClosedXmlEngine(schema: customSchema))
        {
            var safetyEvent = new ValidatedSafetyEvent(
                EventId: "EVT-DYNAMIC-001",
                ObservationId: "OBS-DYNAMIC-001",
                ProjectName: "Manufacturing Plant 7",
                SubcontractorName: "Acme Industrial Services",
                SubcontractorTab: "Site_Safety_Summary",
                YearIndex: 1,
                MonthIndex: 1,
                Category: IndicatorCategory.Leading,
                KpiField: "hazard_observations",
                RiskSeverity: RiskSeverity.Low,
                SopClauseCitation: "ISO 45001 Clause 6.1.2"
            );

            engine.ApplyValidatedEvent(safetyEvent);

            // Assert mutated cell
            var ws = engine.Workbook.Worksheet("Site_Safety_Summary");
            ws.Cell("E6").GetDouble().Should().Be(1.0);

            // Assert formula preserved
            ws.Cell("C6").HasFormula.Should().BeTrue();
            ws.Cell("C6").FormulaA1.Should().Be("SUM(D6:E6)");
        }

        // Clean up
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, true);
        }
    }
}
