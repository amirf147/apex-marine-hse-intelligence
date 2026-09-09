// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json.Serialization;

namespace EnterpriseHse.Core.Models;

/// <summary>
/// Execution telemetry capturing cloud unit economics, tokens, and latency.
/// </summary>
public sealed record ExecutionTelemetry(
    [property: JsonPropertyName("prompt_tokens")] int PromptTokens = 412,
    [property: JsonPropertyName("completion_tokens")] int CompletionTokens = 128,
    [property: JsonPropertyName("total_tokens")] int TotalTokens = 540,
    [property: JsonPropertyName("latency_ms")] long LatencyMs = 520,
    [property: JsonPropertyName("cost_usd")] double CostUsd = 0.000348,
    [property: JsonPropertyName("model")] string Model = "gpt-4o",
    [property: JsonPropertyName("region")] string Region = "swedencentral"
);

/// <summary>
/// Immutable audit receipt generated after workbook mutation.
/// </summary>
public sealed record AuditReceipt(
    [property: JsonPropertyName("receipt_id")] string ReceiptId,
    [property: JsonPropertyName("timestamp")] string Timestamp,
    [property: JsonPropertyName("organization_id")] string OrganizationId,
    [property: JsonPropertyName("event")] ValidatedSafetyEvent Event,
    [property: JsonPropertyName("target_workbook")] string TargetWorkbook,
    [property: JsonPropertyName("cell_updated")] string CellUpdated,
    [property: JsonPropertyName("sha256_checksum")] string Sha256Checksum = "",
    [property: JsonPropertyName("telemetry")] ExecutionTelemetry? Telemetry = null
);
