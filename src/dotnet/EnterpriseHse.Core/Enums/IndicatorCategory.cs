// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json.Serialization;

namespace EnterpriseHse.Core.Enums;

/// <summary>
/// Safety indicator classification (Leading vs Lagging) per ISO 45001 & APEX-SOP-001.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum IndicatorCategory
{
    [JsonPropertyName("Leading")]
    Leading,

    [JsonPropertyName("Lagging")]
    Lagging
}
