// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json.Serialization;

namespace EnterpriseHse.Core.Models;

/// <summary>
/// Declarative mapping schema for enterprise HSE spreadsheet templates.
/// </summary>
public sealed record SpreadsheetTemplateSchema(
    [property: JsonPropertyName("schema_version")] string SchemaVersion,
    [property: JsonPropertyName("template_name")] string TemplateName,
    [property: JsonPropertyName("template_path")] string TemplatePath,
    [property: JsonPropertyName("month_row_offset")] int MonthRowOffset = 6,
    [property: JsonPropertyName("sheet_routing_mode")] string SheetRoutingMode = "subcontractor_tabs",
    [property: JsonPropertyName("sheet_names")] IReadOnlyList<string>? SheetNames = null,
    [property: JsonPropertyName("column_mapping")] IReadOnlyDictionary<string, string>? ColumnMapping = null,
    [property: JsonPropertyName("protected_formula_columns")] IReadOnlyList<string>? ProtectedFormulaColumns = null,
    [property: JsonPropertyName("summary_bindings")] IReadOnlyDictionary<string, int>? SummaryBindings = null
);
