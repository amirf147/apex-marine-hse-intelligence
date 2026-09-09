// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Diagnostics;
using EnterpriseHse.Core.Interfaces;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace EnterpriseHse.SemanticKernel.Telemetry;

/// <summary>
/// Microsoft.Extensions.AI DelegatingChatClient middleware that intercepts all LLM calls across
/// all agents, extracting deterministic token usage, provider rate-limit headers, and HTTP 429 throttle events.
/// </summary>
public sealed class QuotaTrackingChatClient : DelegatingChatClient
{
    private readonly IAiUsageAndQuotaLedger _ledger;
    private readonly ILogger<QuotaTrackingChatClient> _logger;

    public QuotaTrackingChatClient(
        IChatClient innerClient,
        IAiUsageAndQuotaLedger ledger,
        ILogger<QuotaTrackingChatClient> logger
    ) : base(innerClient)
    {
        _ledger = ledger;
        _logger = logger;
    }

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> chatMessages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        string agentName = AgentCallingContext.Current;
        string model = options?.ModelId ?? "gpt-4o";
        string provider = "AzureOpenAI";

        // Check if provider is currently throttled
        var quotaStatus = _ledger.GetQuotaStatus(provider, model);
        if (quotaStatus.IsThrottled && quotaStatus.RetryAfterSeconds > 0)
        {
            _logger.LogWarning(
                "Circuit Breaker: Agent '{Agent}' blocked from calling '{Model}'. Provider is throttled for {Seconds}s.",
                agentName, model, quotaStatus.RetryAfterSeconds
            );
            throw new InvalidOperationException(
                $"Rate limit cooldown active for {model}. Retry after {quotaStatus.RetryAfterSeconds} seconds."
            );
        }

        var stopwatch = Stopwatch.StartNew();

        try
        {
            var response = await base.GetResponseAsync(chatMessages, options, cancellationToken);
            stopwatch.Stop();

            // 1. Extract exact token usage from ChatResponse.Usage if provided by LLM runtime
            int promptTokens = (int)(response.Usage?.InputTokenCount ?? 0);
            int completionTokens = (int)(response.Usage?.OutputTokenCount ?? 0);

            // Fallback estimation if runtime returns null usage
            if (promptTokens == 0)
            {
                int charSum = 0;
                foreach (var msg in chatMessages) charSum += (msg.Text?.Length ?? 0);
                promptTokens = Math.Max(20, charSum / 4);
            }
            if (completionTokens == 0)
            {
                completionTokens = Math.Max(20, (response.Text?.Length ?? 0) / 4);
            }

            // 2. Extract provider rate-limit headers from AdditionalProperties
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (response.AdditionalProperties != null)
            {
                foreach (var (k, v) in response.AdditionalProperties)
                {
                    if (k.StartsWith("x-ratelimit", StringComparison.OrdinalIgnoreCase) && v != null)
                    {
                        headers[k] = v.ToString()!;
                    }
                }
            }

            // 3. Record in ledger under the active agent
            _ledger.RecordInvocation(
                agentName: agentName,
                provider: provider,
                model: model,
                promptTokens: promptTokens,
                completionTokens: completionTokens,
                latency: stopwatch.Elapsed,
                responseHeaders: headers
            );

            _logger.LogInformation(
                "AI Invocation: Agent='{Agent}' Model='{Model}' In={Prompt} Out={Comp} Latency={Latency}ms",
                agentName, model, promptTokens, completionTokens, stopwatch.ElapsedMilliseconds
            );

            return response;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            // Detect HTTP 429 Too Many Requests or quota exceeded
            string exMsg = ex.ToString();
            bool is429 = exMsg.Contains("429") 
                || exMsg.Contains("TooManyRequests", StringComparison.OrdinalIgnoreCase)
                || exMsg.Contains("Rate limit reached", StringComparison.OrdinalIgnoreCase)
                || exMsg.Contains("quota", StringComparison.OrdinalIgnoreCase);

            if (is429)
            {
                TimeSpan retryAfter = TimeSpan.FromSeconds(30);

                // Attempt to parse Retry-After from exception text
                var match = System.Text.RegularExpressions.Regex.Match(exMsg, @"retry[- ]after[:= ]*(\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (match.Success && int.TryParse(match.Groups[1].Value, out int sec))
                {
                    retryAfter = TimeSpan.FromSeconds(sec);
                }

                _logger.LogError(
                    ex, "AI Rate Limit Throttled (HTTP 429) on model '{Model}' for agent '{Agent}'. Cooldown set to {Sec}s.",
                    model, agentName, (int)retryAfter.TotalSeconds
                );

                _ledger.RecordThrottleEvent(agentName, provider, model, retryAfter, ex.Message);
            }

            throw;
        }
    }
}
