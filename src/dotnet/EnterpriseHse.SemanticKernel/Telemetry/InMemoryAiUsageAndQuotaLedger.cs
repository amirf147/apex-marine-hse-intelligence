// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Collections.Concurrent;
using System.Globalization;
using EnterpriseHse.Core.Interfaces;
using EnterpriseHse.Core.Models;

namespace EnterpriseHse.SemanticKernel.Telemetry;

/// <summary>
/// Thread-safe in-memory ledger tracking multi-agent token usage,
/// commercial cloud unit economics, and provider quota ceilings.
/// </summary>
public sealed class InMemoryAiUsageAndQuotaLedger : IAiUsageAndQuotaLedger
{
    private sealed class AgentStats
    {
        public int TotalCalls;
        public long PromptTokens;
        public long CompletionTokens;
        public long TotalLatencyMs;
        public double TotalCostUsd;
    }

    private sealed class ModelQuotaState
    {
        public int RemainingRequests = 500;
        public int RemainingTokens = 30000;
        public int ResetRequestsSeconds = 0;
        public int ResetTokensSeconds = 0;
        public DateTime? ThrottledUntilUtc = null;
        public DateTime LastUpdatedUtc = DateTime.UtcNow;
    }

    private readonly ConcurrentDictionary<string, AgentStats> _agentStats = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, ModelQuotaState> _modelQuotas = new(StringComparer.OrdinalIgnoreCase);

    private int _globalCalls;
    private long _globalPromptTokens;
    private long _globalCompletionTokens;
    private double _globalCostUsd;
    private readonly object _syncLock = new();

    public void RecordInvocation(
        string agentName,
        string provider,
        string model,
        int promptTokens,
        int completionTokens,
        TimeSpan latency,
        IReadOnlyDictionary<string, string>? responseHeaders = null
    )
    {
        double callCost = CalculateCost(model, promptTokens, completionTokens);
        long latencyMs = (long)latency.TotalMilliseconds;

        var stats = _agentStats.GetOrAdd(agentName, _ => new AgentStats());
        lock (stats)
        {
            stats.TotalCalls++;
            stats.PromptTokens += promptTokens;
            stats.CompletionTokens += completionTokens;
            stats.TotalLatencyMs += latencyMs;
            stats.TotalCostUsd += callCost;
        }

        lock (_syncLock)
        {
            _globalCalls++;
            _globalPromptTokens += promptTokens;
            _globalCompletionTokens += completionTokens;
            _globalCostUsd += callCost;
        }

        if (responseHeaders != null && responseHeaders.Count > 0)
        {
            UpdateQuotaFromHeaders(model, responseHeaders);
        }
    }

    public void RecordThrottleEvent(
        string agentName,
        string provider,
        string model,
        TimeSpan retryAfter,
        string? reason = null
    )
    {
        var quota = _modelQuotas.GetOrAdd(model, _ => new ModelQuotaState());
        lock (quota)
        {
            quota.ThrottledUntilUtc = DateTime.UtcNow.Add(retryAfter);
            quota.RemainingRequests = 0;
            quota.RemainingTokens = 0;
            quota.LastUpdatedUtc = DateTime.UtcNow;
        }
    }

    public ProviderQuotaStatus GetQuotaStatus(string provider = "AzureOpenAI", string model = "gpt-4o")
    {
        var quota = _modelQuotas.GetOrAdd(model, _ => new ModelQuotaState());
        lock (quota)
        {
            bool isThrottled = quota.ThrottledUntilUtc.HasValue && DateTime.UtcNow < quota.ThrottledUntilUtc.Value;
            int retryAfterSec = isThrottled 
                ? (int)Math.Max(1, (quota.ThrottledUntilUtc!.Value - DateTime.UtcNow).TotalSeconds) 
                : 0;

            string status = isThrottled 
                ? "Throttled" 
                : (quota.RemainingTokens < 5000 || quota.RemainingRequests < 10) 
                    ? "Warning" 
                    : "Nominal";

            return new ProviderQuotaStatus(
                Provider: provider,
                Model: model,
                IsThrottled: isThrottled,
                RemainingRequests: quota.RemainingRequests,
                RemainingTokens: quota.RemainingTokens,
                ResetRequestsSeconds: quota.ResetRequestsSeconds,
                ResetTokensSeconds: quota.ResetTokensSeconds,
                RetryAfterSeconds: retryAfterSec,
                Status: status
            );
        }
    }

    public IReadOnlyDictionary<string, AgentUsageMetrics> GetAgentBreakdown()
    {
        var result = new Dictionary<string, AgentUsageMetrics>(StringComparer.OrdinalIgnoreCase);
        foreach (var (agentName, stats) in _agentStats)
        {
            lock (stats)
            {
                long totalTokens = stats.PromptTokens + stats.CompletionTokens;
                long avgLatency = stats.TotalCalls > 0 ? stats.TotalLatencyMs / stats.TotalCalls : 0;
                result[agentName] = new AgentUsageMetrics(
                    AgentName: agentName,
                    TotalCalls: stats.TotalCalls,
                    PromptTokens: stats.PromptTokens,
                    CompletionTokens: stats.CompletionTokens,
                    TotalTokens: totalTokens,
                    CostUsd: stats.TotalCostUsd,
                    AverageLatencyMs: avgLatency
                );
            }
        }
        return result;
    }

    public SessionCumulativeTotals GetSessionTotals()
    {
        lock (_syncLock)
        {
            return new SessionCumulativeTotals(
                TotalCalls: _globalCalls,
                TotalPromptTokens: _globalPromptTokens,
                TotalCompletionTokens: _globalCompletionTokens,
                GrandTotalTokens: _globalPromptTokens + _globalCompletionTokens,
                TotalCostUsd: _globalCostUsd
            );
        }
    }

    public UnifiedAiTelemetryEnvelope BuildEnvelope(
        string requestId,
        string activeAgentName,
        int turnPromptTokens,
        int turnCompletionTokens,
        TimeSpan turnLatency,
        string provider = "AzureOpenAI",
        string model = "gpt-4o"
    )
    {
        double turnCost = CalculateCost(model, turnPromptTokens, turnCompletionTokens);
        var turnUsage = new AgentUsageMetrics(
            AgentName: activeAgentName,
            TotalCalls: 1,
            PromptTokens: turnPromptTokens,
            CompletionTokens: turnCompletionTokens,
            TotalTokens: turnPromptTokens + turnCompletionTokens,
            CostUsd: turnCost,
            AverageLatencyMs: (long)turnLatency.TotalMilliseconds
        );

        return new UnifiedAiTelemetryEnvelope(
            RequestId: requestId,
            TurnUsage: turnUsage,
            QuotaStatus: GetQuotaStatus(provider, model),
            AgentBreakdown: GetAgentBreakdown(),
            SessionTotals: GetSessionTotals()
        );
    }

    private void UpdateQuotaFromHeaders(string model, IReadOnlyDictionary<string, string> headers)
    {
        var quota = _modelQuotas.GetOrAdd(model, _ => new ModelQuotaState());
        lock (quota)
        {
            quota.LastUpdatedUtc = DateTime.UtcNow;

            foreach (var (k, v) in headers)
            {
                var lowerKey = k.ToLowerInvariant();
                if (lowerKey.Contains("remaining-requests") && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int remReq))
                {
                    quota.RemainingRequests = remReq;
                }
                else if (lowerKey.Contains("remaining-tokens") && int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int remTok))
                {
                    quota.RemainingTokens = remTok;
                }
                else if (lowerKey.Contains("reset-requests") && ParseSeconds(v, out int rReqSec))
                {
                    quota.ResetRequestsSeconds = rReqSec;
                }
                else if (lowerKey.Contains("reset-tokens") && ParseSeconds(v, out int rTokSec))
                {
                    quota.ResetTokensSeconds = rTokSec;
                }
            }
        }
    }

    private static bool ParseSeconds(string val, out int seconds)
    {
        if (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out seconds))
        {
            return true;
        }

        // Sometimes rate-limit reset headers are formatted like "6m0s" or "200ms"
        if (val.EndsWith("ms", StringComparison.OrdinalIgnoreCase) && double.TryParse(val[..^2], NumberStyles.Float, CultureInfo.InvariantCulture, out double ms))
        {
            seconds = (int)Math.Ceiling(ms / 1000.0);
            return true;
        }

        if (val.EndsWith("s", StringComparison.OrdinalIgnoreCase) && double.TryParse(val[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out double sec))
        {
            seconds = (int)Math.Ceiling(sec);
            return true;
        }

        seconds = 0;
        return false;
    }

    private static double CalculateCost(string model, int promptTokens, int completionTokens)
    {
        // Commercial rates for Sweden Central GPT-4o / GPT-4o-mini
        if (model.Contains("mini", StringComparison.OrdinalIgnoreCase))
        {
            return (promptTokens * 0.00000015) + (completionTokens * 0.00000060);
        }

        return (promptTokens * 0.0000025) + (completionTokens * 0.0000100);
    }
}
