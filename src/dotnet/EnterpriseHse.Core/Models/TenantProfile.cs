// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json.Serialization;

namespace EnterpriseHse.Core.Models;

/// <summary>
/// Tenant organization profile defining regulatory baselines, knowledge base, and spreadsheet schema paths.
/// </summary>
public sealed record TenantProfile(
    [property: JsonPropertyName("profile_version")] string ProfileVersion,
    [property: JsonPropertyName("organization_id")] string OrganizationId,
    [property: JsonPropertyName("organization_name")] string OrganizationName,
    [property: JsonPropertyName("sop_index_path")] string SopIndexPath,
    [property: JsonPropertyName("template_schema_path")] string TemplateSchemaPath,
    [property: JsonPropertyName("industry_sector")] string IndustrySector = "General Industry",
    [property: JsonPropertyName("work_hours_baseline")] double WorkHoursBaseline = 200_000.0,
    [property: JsonPropertyName("governing_standards")] IReadOnlyList<string>? GoverningStandards = null
);
