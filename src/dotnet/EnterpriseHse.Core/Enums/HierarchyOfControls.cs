// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json.Serialization;

namespace EnterpriseHse.Core.Enums;

/// <summary>
/// 5-Tier Hierarchy of Controls defined in ISO 45001:2018 Section 8.1.2 & Apex Maritime APEX-SOP-002 Section 6.3.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HierarchyOfControls
{
    [JsonPropertyName("Elimination")]
    Elimination,

    [JsonPropertyName("Substitution")]
    Substitution,

    [JsonPropertyName("Engineering Controls")]
    EngineeringControls,

    [JsonPropertyName("Administrative Controls")]
    AdministrativeControls,

    [JsonPropertyName("Personal Protective Equipment")]
    PersonalProtectiveEquipment
}
