// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using EnterpriseHse.Core.Models;

namespace EnterpriseHse.Core.Interfaces;

/// <summary>
/// Abstraction seam for spreadsheet manipulation engines.
/// Decouples multi-agent orchestration and cloud ingestion from specific Excel libraries.
/// </summary>
public interface ISpreadsheetEngine : IDisposable
{
    SpreadsheetTemplateSchema Schema { get; }

    string ResolveSubcontractorTab(string subcontractorName);

    (string tabName, string cellCoordinate) CalculateTargetCell(string subcontractorName, string kpiField, int monthIndex);

    (string cellUpdated, string sha256Checksum) UpdateIncidentCell(ValidatedSafetyEvent safetyEvent);

    string ApplyValidatedEvent(ValidatedSafetyEvent safetyEvent);

    string WriteMonthlyKpi(MonthlySubcontractorKpi kpi);

    string Save(string? outputPath = null);

    byte[] SaveToBytes();

    string ComputeChecksum();

    bool IsFormulaProtected(string column);

    string GetCellValue(string worksheetName, string cellAddress);

    string GetCellFormula(string worksheetName, string cellAddress);
}
