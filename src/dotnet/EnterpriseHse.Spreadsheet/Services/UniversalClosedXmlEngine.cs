// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json;
using ClosedXML.Excel;
using EnterpriseHse.Core.Interfaces;
using EnterpriseHse.Core.Models;

namespace EnterpriseHse.Spreadsheet.Services;

/// <summary>
/// High-performance ClosedXML spreadsheet manipulation engine for enterprise HSE reporting.
/// Driven by declarative SpreadsheetTemplateSchema configurations.
/// Preserves native Excel formulas without XML corruption.
/// </summary>
public sealed class UniversalClosedXmlEngine : ISpreadsheetEngine
{
    private readonly XLWorkbook _workbook;
    private readonly SpreadsheetTemplateSchema _schema;
    private readonly Dictionary<string, string> _subcontractorRegistry = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _protectedFormulaColumns;

    public SpreadsheetTemplateSchema Schema => _schema;
    public IXLWorkbook Workbook => _workbook;

    public UniversalClosedXmlEngine(string? templatePath = null, SpreadsheetTemplateSchema? schema = null, string? schemaPath = null)
    {
        // 1. Resolve Schema
        if (schema != null)
        {
            _schema = schema;
        }
        else if (!string.IsNullOrEmpty(schemaPath) && File.Exists(schemaPath))
        {
            var json = File.ReadAllText(schemaPath);
            _schema = JsonSerializer.Deserialize<SpreadsheetTemplateSchema>(json)
                      ?? throw new InvalidOperationException($"Failed to deserialize schema at {schemaPath}");
        }
        else
        {
            // Fallback default schema for maritime EPC APEX-SOP-001
            _schema = CreateDefaultMaritimeSchema();
        }

        // 2. Resolve Template File Path
        var resolvedTemplatePath = templatePath ?? _schema.TemplatePath;
        if (!Path.IsPathRooted(resolvedTemplatePath))
        {
            var repoRoot = FindRepoRoot();
            resolvedTemplatePath = Path.Combine(repoRoot, resolvedTemplatePath);
        }

        if (!File.Exists(resolvedTemplatePath))
        {
            throw new FileNotFoundException($"Master template workbook not found at: {resolvedTemplatePath}");
        }

        _workbook = new XLWorkbook(resolvedTemplatePath, new LoadOptions { RecalculateAllFormulas = false });
        _protectedFormulaColumns = new HashSet<string>(_schema.ProtectedFormulaColumns ?? [], StringComparer.OrdinalIgnoreCase);

        DiscoverSubcontractorTabs();
    }

    private void DiscoverSubcontractorTabs()
    {
        if (_schema.SummaryBindings == null) return;

        if (_workbook.TryGetWorksheet("SUMMARY", out var summaryWs))
        {
            foreach (var (sheetName, row) in _schema.SummaryBindings)
            {
                var nameCell = summaryWs.Cell($"AB{row}");
                var nameVal = nameCell.GetString();
                if (!string.IsNullOrWhiteSpace(nameVal))
                {
                    _subcontractorRegistry[nameVal.Trim()] = sheetName;
                }
            }
        }
    }

    public string ResolveSubcontractorTab(string subcontractorName)
    {
        var cleanName = subcontractorName.Trim();
        if (_subcontractorRegistry.TryGetValue(cleanName, out var existingTab))
        {
            return existingTab;
        }

        if (_workbook.Worksheets.Contains(cleanName))
        {
            _subcontractorRegistry[cleanName] = cleanName;
            return cleanName;
        }

        var sheetNames = _schema.SheetNames ?? [];
        var assignedTabs = new HashSet<string>(_subcontractorRegistry.Values, StringComparer.OrdinalIgnoreCase);

        foreach (var tabName in sheetNames)
        {
            if (!assignedTabs.Contains(tabName) && _workbook.Worksheets.Contains(tabName))
            {
                _subcontractorRegistry[cleanName] = tabName;

                // Update SUMMARY sheet AB row
                if (_schema.SummaryBindings != null &&
                    _schema.SummaryBindings.TryGetValue(tabName, out var row) &&
                    _workbook.TryGetWorksheet("SUMMARY", out var summaryWs))
                {
                    summaryWs.Cell($"AB{row}").Value = cleanName;
                }

                return tabName;
            }
        }

        return sheetNames.Count > 0 ? sheetNames[0] : "Sub 1";
    }

    public static int GetRowIndex(int yearIndex, int monthIndex, int baseOffset = 6)
    {
        var baseRow = yearIndex switch
        {
            1 => baseOffset,
            2 => baseOffset + 13,
            3 => baseOffset + 26,
            _ => throw new ArgumentOutOfRangeException(nameof(yearIndex), $"Invalid year index: {yearIndex}. Must be 1, 2, or 3.")
        };

        if (monthIndex is < 1 or > 12)
        {
            throw new ArgumentOutOfRangeException(nameof(monthIndex), $"Invalid month index: {monthIndex}. Must be between 1 and 12.");
        }

        return baseRow + (monthIndex - 1);
    }

    public string WriteMonthlyKpi(MonthlySubcontractorKpi kpi)
    {
        var tabName = kpi.SubcontractorTab;
        if (!_workbook.Worksheets.Contains(tabName))
        {
            tabName = ResolveSubcontractorTab(kpi.SubcontractorName);
        }

        var ws = _workbook.Worksheet(tabName);
        var row = GetRowIndex(kpi.YearIndex, kpi.MonthIndex, _schema.MonthRowOffset);

        // Update SUMMARY tab name
        if (_schema.SummaryBindings != null &&
            _schema.SummaryBindings.TryGetValue(tabName, out var sumRow) &&
            _workbook.TryGetWorksheet("SUMMARY", out var summaryWs))
        {
            summaryWs.Cell($"AB{sumRow}").Value = kpi.SubcontractorName;
        }

        var colMap = _schema.ColumnMapping ?? new Dictionary<string, string>();

        // Working Hours
        if (colMap.TryGetValue("working_hours", out var hoursCol))
        {
            ws.Cell($"{hoursCol}{row}").Value = kpi.WorkingHours;
        }

        // Leading Indicators
        SetCellIfMapped(ws, row, colMap, "audits", kpi.Leading.Audits);
        SetCellIfMapped(ws, row, colMap, "training_hours", kpi.Leading.TrainingHours);
        SetCellIfMapped(ws, row, colMap, "jsa_count", kpi.Leading.JsaCount);
        SetCellIfMapped(ws, row, colMap, "safety_info_participants", kpi.Leading.SafetyInfoParticipants);
        SetCellIfMapped(ws, row, colMap, "hazard_observations", kpi.Leading.HazardObservations);
        SetCellIfMapped(ws, row, colMap, "near_misses", kpi.Leading.NearMisses);
        SetCellIfMapped(ws, row, colMap, "safety_walks", kpi.Leading.SafetyWalks);

        // Lagging Indicators
        SetCellIfMapped(ws, row, colMap, "first_aid", kpi.Lagging.FirstAid);
        SetCellIfMapped(ws, row, colMap, "medical_treatment", kpi.Lagging.MedicalTreatment);
        SetCellIfMapped(ws, row, colMap, "restricted_work", kpi.Lagging.RestrictedWork);
        SetCellIfMapped(ws, row, colMap, "lost_time_incidents", kpi.Lagging.LostTimeIncidents);
        SetCellIfMapped(ws, row, colMap, "lost_workday_cases", kpi.Lagging.LostTimeIncidents);
        SetCellIfMapped(ws, row, colMap, "permanent_total_disability", kpi.Lagging.PermanentTotalDisability);
        SetCellIfMapped(ws, row, colMap, "permanent_partial_disability", kpi.Lagging.PermanentPartialDisability);
        SetCellIfMapped(ws, row, colMap, "fatalities", kpi.Lagging.Fatalities);
        SetCellIfMapped(ws, row, colMap, "commuting_accidents", kpi.Lagging.CommutingAccidents);
        SetCellIfMapped(ws, row, colMap, "environmental_accidents", kpi.Lagging.EnvironmentalAccidents);
        SetCellIfMapped(ws, row, colMap, "sick_leave_days", kpi.Lagging.SickLeaveDays);

        return $"Updated {tabName} Row {row} for {kpi.SubcontractorName} (Month {kpi.MonthIndex}, Year {kpi.YearIndex})";
    }

    public string ApplyValidatedEvent(ValidatedSafetyEvent safetyEvent)
    {
        var tabName = safetyEvent.SubcontractorTab;
        if (!_workbook.Worksheets.Contains(tabName))
        {
            tabName = ResolveSubcontractorTab(safetyEvent.SubcontractorName);
        }

        var ws = _workbook.Worksheet(tabName);
        var row = GetRowIndex(safetyEvent.YearIndex, safetyEvent.MonthIndex, _schema.MonthRowOffset);

        var colMap = _schema.ColumnMapping ?? new Dictionary<string, string>();
        if (!colMap.TryGetValue(safetyEvent.KpiField, out var col))
        {
            throw new KeyNotFoundException($"Unknown KPI field: '{safetyEvent.KpiField}' cannot be mapped to a column.");
        }

        var cellCoord = $"{col}{row}";
        var cell = ws.Cell(cellCoord);

        var currentVal = cell.TryGetValue<double>(out var num) ? num : 0.0;
        var newVal = currentVal + 1;
        cell.Value = newVal;

        return $"Incremented {cellCoord} in {tabName} to {newVal} ({safetyEvent.KpiField})";
    }

    public string SaveWorkbook(string? outputPath = null)
    {
        if (string.IsNullOrEmpty(outputPath))
        {
            var repoRoot = FindRepoRoot();
            var outputDir = Path.Combine(repoRoot, "output");
            Directory.CreateDirectory(outputDir);
            var timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");
            outputPath = Path.Combine(outputDir, $"APEX-SOP-001_KPI_Report_{timestamp}.xlsx");
        }

        var targetDir = Path.GetDirectoryName(Path.GetFullPath(outputPath));
        if (!string.IsNullOrEmpty(targetDir))
        {
            Directory.CreateDirectory(targetDir);
        }

        _workbook.SaveAs(outputPath);
        return outputPath;
    }

    public string Save(string? outputPath = null) => SaveWorkbook(outputPath);

    public byte[] SaveToBytes()
    {
        using var ms = new MemoryStream();
        _workbook.SaveAs(ms);
        return ms.ToArray();
    }

    public string ComputeChecksum()
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        var bytes = SaveToBytes();
        var hash = sha.ComputeHash(bytes);
        return Convert.ToHexStringLower(hash);
    }

    public (string tabName, string cellCoordinate) CalculateTargetCell(string subcontractorName, string kpiField, int monthIndex)
    {
        var tabName = ResolveSubcontractorTab(subcontractorName);
        var row = GetRowIndex(1, monthIndex, _schema.MonthRowOffset);
        var colMap = _schema.ColumnMapping ?? new Dictionary<string, string>();
        if (!colMap.TryGetValue(kpiField, out var col))
        {
            throw new KeyNotFoundException($"Unknown KPI field: '{kpiField}' cannot be mapped to a column.");
        }
        return (tabName, $"{col}{row}");
    }

    public (string cellUpdated, string sha256Checksum) UpdateIncidentCell(ValidatedSafetyEvent safetyEvent)
    {
        ApplyValidatedEvent(safetyEvent);
        var (tab, coord) = CalculateTargetCell(safetyEvent.SubcontractorName, safetyEvent.KpiField, safetyEvent.MonthIndex);
        return ($"{tab}!{coord}", ComputeChecksum());
    }

    public bool IsFormulaProtected(string column)
    {
        return _protectedFormulaColumns.Contains(column);
    }

    public string GetCellValue(string worksheetName, string cellAddress)
    {
        var ws = _workbook.Worksheet(worksheetName);
        return ws.Cell(cellAddress).GetString();
    }

    public string GetCellFormula(string worksheetName, string cellAddress)
    {
        var ws = _workbook.Worksheet(worksheetName);
        return ws.Cell(cellAddress).FormulaA1;
    }

    private static void SetCellIfMapped(IXLWorksheet ws, int row, IReadOnlyDictionary<string, string> colMap, string key, object value)
    {
        if (colMap.TryGetValue(key, out var col))
        {
            ws.Cell($"{col}{row}").Value = XLCellValue.FromObject(value);
        }
    }

    private static SpreadsheetTemplateSchema CreateDefaultMaritimeSchema()
    {
        var repoRoot = FindRepoRoot();
        var synthSchemaPath = Path.Combine(repoRoot, "config", "template_schemas", "maritime_subcontractor_monthly.json");
        if (File.Exists(synthSchemaPath))
        {
            var json = File.ReadAllText(synthSchemaPath);
            var parsed = JsonSerializer.Deserialize<SpreadsheetTemplateSchema>(json);
            if (parsed != null) return parsed;
        }

        var templatePath = "data/synthetic_raw/templates/Maritime_HSE_Subcontractor_Monthly_Template.xlsx";

        return new SpreadsheetTemplateSchema(
            SchemaVersion: "1.0",
            TemplateName: "Maritime EPC Subcontractor Monthly KPI Report",
            TemplatePath: templatePath,
            MonthRowOffset: 6,
            SheetRoutingMode: "subcontractor_tabs",
            SheetNames:
            [
                "Sub 1", "Sub 2", "Sub 3", "Sub 4", "Sub 5", "Sub 6",
                "Sub 7", "Sub 8", "Sub 9", "Sub 10", "Sub 11",
                "Sub12", "Sub13", "Sub14", "Sub15", "Sub16", "Sub17",
                "Sub18", "Sub19", "Sub20", "Sub21", "Sub22", "Sub23",
                "Sub24", "Sub25"
            ],
            ColumnMapping: new Dictionary<string, string>
            {
                ["audits"] = "E",
                ["training_hours"] = "F",
                ["jsa_count"] = "G",
                ["safety_info_participants"] = "H",
                ["hazard_observations"] = "I",
                ["near_misses"] = "J",
                ["safety_walks"] = "K",
                ["working_hours"] = "M",
                ["first_aid"] = "O",
                ["medical_treatment"] = "P",
                ["restricted_work"] = "Q",
                ["lost_workday_cases"] = "S",
                ["lost_time_incidents"] = "S",
                ["permanent_total_disability"] = "T",
                ["permanent_partial_disability"] = "U",
                ["fatalities"] = "V",
                ["commuting_accidents"] = "W",
                ["environmental_accidents"] = "X",
                ["sick_leave_days"] = "Y"
            },
            ProtectedFormulaColumns: ["N", "R", "Z", "AA", "AB", "AC", "AD"],
            SummaryBindings: new Dictionary<string, int>
            {
                ["Sub 1"] = 140, ["Sub 2"] = 141, ["Sub 3"] = 144, ["Sub 4"] = 148, ["Sub 5"] = 146,
                ["Sub 6"] = 147, ["Sub 7"] = 149, ["Sub 8"] = 150, ["Sub 9"] = 142, ["Sub 10"] = 143,
                ["Sub 11"] = 145, ["Sub12"] = 151, ["Sub13"] = 152, ["Sub14"] = 153, ["Sub15"] = 154,
                ["Sub16"] = 155, ["Sub17"] = 156, ["Sub18"] = 157, ["Sub19"] = 158, ["Sub20"] = 159,
                ["Sub21"] = 160, ["Sub22"] = 161, ["Sub23"] = 162, ["Sub24"] = 163, ["Sub25"] = 164
            }
        );
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (Directory.Exists(Path.Combine(dir, "data")) && Directory.Exists(Path.Combine(dir, "src")))
            {
                return dir;
            }
            var parent = Directory.GetParent(dir);
            if (parent == null) break;
            dir = parent.FullName;
        }
        return Directory.GetCurrentDirectory();
    }

    public void Dispose()
    {
        _workbook.Dispose();
    }
}
