// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

namespace EnterpriseHse.Core.Models;

/// <summary>
/// Granular telemetry metrics recorded for an individual agent invocation.
/// </summary>
public sealed record AgentUsageMetrics(
    string AgentName,
    int TotalCalls,
    long PromptTokens,
    long CompletionTokens,
    long TotalTokens,
    double CostUsd,
    long AverageLatencyMs
);

/// <summary>
/// Status and health of the active LLM provider quota.
/// </summary>
public sealed record ProviderQuotaStatus(
    string Provider,
    string Model,
    bool IsThrottled,
    int RemainingRequests,
    int RemainingTokens,
    int ResetRequestsSeconds,
    int ResetTokensSeconds,
    int RetryAfterSeconds,
    string Status
);

/// <summary>
/// Cumulative session totals across all agents and models.
/// </summary>
public sealed record SessionCumulativeTotals(
    int TotalCalls,
    long TotalPromptTokens,
    long TotalCompletionTokens,
    long GrandTotalTokens,
    double TotalCostUsd
);

/// <summary>
/// Unified multi-agent telemetry envelope returned in HTTP responses and audit receipts.
/// </summary>
public sealed record UnifiedAiTelemetryEnvelope(
    string RequestId,
    AgentUsageMetrics TurnUsage,
    ProviderQuotaStatus QuotaStatus,
    IReadOnlyDictionary<string, AgentUsageMetrics> AgentBreakdown,
    SessionCumulativeTotals SessionTotals
);
