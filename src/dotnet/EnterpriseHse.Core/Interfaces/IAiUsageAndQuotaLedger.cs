// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using EnterpriseHse.Core.Models;

namespace EnterpriseHse.Core.Interfaces;

/// <summary>
/// Centralized enterprise ledger for tracking multi-agent token usage,
/// commercial cloud unit economics, and provider quota ceilings.
/// </summary>
public interface IAiUsageAndQuotaLedger
{
    /// <summary>
    /// Records a completed LLM invocation turn under the calling agent.
    /// </summary>
    void RecordInvocation(
        string agentName,
        string provider,
        string model,
        int promptTokens,
        int completionTokens,
        TimeSpan latency,
        IReadOnlyDictionary<string, string>? responseHeaders = null
    );

    /// <summary>
    /// Records an HTTP 429 throttling or quota exceeded event.
    /// </summary>
    void RecordThrottleEvent(
        string agentName,
        string provider,
        string model,
        TimeSpan retryAfter,
        string? reason = null
    );

    /// <summary>
    /// Gets the current quota and rate limit status for a provider and model.
    /// </summary>
    ProviderQuotaStatus GetQuotaStatus(string provider = "AzureOpenAI", string model = "gpt-4o");

    /// <summary>
    /// Gets the discrete breakdown of usage across all registered agents.
    /// </summary>
    IReadOnlyDictionary<string, AgentUsageMetrics> GetAgentBreakdown();

    /// <summary>
    /// Gets the cumulative session totals.
    /// </summary>
    SessionCumulativeTotals GetSessionTotals();

    /// <summary>
    /// Builds a snapshot envelope for the current request turn.
    /// </summary>
    UnifiedAiTelemetryEnvelope BuildEnvelope(
        string requestId,
        string activeAgentName,
        int turnPromptTokens,
        int turnCompletionTokens,
        TimeSpan turnLatency,
        string provider = "AzureOpenAI",
        string model = "gpt-4o"
    );
}
