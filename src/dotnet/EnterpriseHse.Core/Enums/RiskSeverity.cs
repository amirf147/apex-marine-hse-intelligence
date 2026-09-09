// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json.Serialization;

namespace EnterpriseHse.Core.Enums;

/// <summary>
/// 4-tier risk severity classification per ISO 31000 standard.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum RiskSeverity
{
    [JsonPropertyName("Low")]
    Low,

    [JsonPropertyName("Medium")]
    Medium,

    [JsonPropertyName("High")]
    High,

    [JsonPropertyName("Critical")]
    Critical
}
