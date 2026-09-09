// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using EnterpriseHse.Core.Interfaces;
using EnterpriseHse.SemanticKernel.Agents;
using EnterpriseHse.SemanticKernel.Telemetry;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EnterpriseHse.Tests.Cloud;

public sealed class AiGatewayLedgerTests
{
    [Fact]
    public void Ledger_RecordsInvocationsPerAgent_AndAggregatesSessionTotals()
    {
        var ledger = new InMemoryAiUsageAndQuotaLedger();

        // 1. Record invocation under ChatIntakeAgent
        ledger.RecordInvocation(
            agentName: "ChatIntakeAgent",
            provider: "AzureOpenAI",
            model: "gpt-4o",
            promptTokens: 250,
            completionTokens: 50,
            latency: TimeSpan.FromMilliseconds(450)
        );

        // 2. Record invocation under ComplianceRagAuditor
        ledger.RecordInvocation(
            agentName: "ComplianceRagAuditor",
            provider: "AzureOpenAI",
            model: "gpt-4o",
            promptTokens: 500,
            completionTokens: 100,
            latency: TimeSpan.FromMilliseconds(800)
        );

        // 3. Verify Agent Breakdown
        var breakdown = ledger.GetAgentBreakdown();
        Assert.Equal(2, breakdown.Count);

        Assert.True(breakdown.ContainsKey("ChatIntakeAgent"));
        Assert.Equal(1, breakdown["ChatIntakeAgent"].TotalCalls);
        Assert.Equal(300, breakdown["ChatIntakeAgent"].TotalTokens);

        Assert.True(breakdown.ContainsKey("ComplianceRagAuditor"));
        Assert.Equal(1, breakdown["ComplianceRagAuditor"].TotalCalls);
        Assert.Equal(600, breakdown["ComplianceRagAuditor"].TotalTokens);

        // 4. Verify Session Aggregates
        var session = ledger.GetSessionTotals();
        Assert.Equal(2, session.TotalCalls);
        Assert.Equal(750, session.TotalPromptTokens);
        Assert.Equal(150, session.TotalCompletionTokens);
        Assert.Equal(900, session.GrandTotalTokens);
        Assert.True(session.TotalCostUsd > 0.0);
    }

    [Fact]
    public void Ledger_ParsesRateLimitHeaders_UpdatesQuotaSnapshot()
    {
        var ledger = new InMemoryAiUsageAndQuotaLedger();

        var headers = new Dictionary<string, string>
        {
            ["x-ratelimit-remaining-requests"] = "482",
            ["x-ratelimit-remaining-tokens"] = "28450",
            ["x-ratelimit-reset-requests"] = "2s",
            ["x-ratelimit-reset-tokens"] = "15s"
        };

        ledger.RecordInvocation(
            agentName: "ChatIntakeAgent",
            provider: "AzureOpenAI",
            model: "gpt-4o",
            promptTokens: 100,
            completionTokens: 30,
            latency: TimeSpan.FromMilliseconds(300),
            responseHeaders: headers
        );

        var quota = ledger.GetQuotaStatus("AzureOpenAI", "gpt-4o");
        Assert.False(quota.IsThrottled);
        Assert.Equal(482, quota.RemainingRequests);
        Assert.Equal(28450, quota.RemainingTokens);
        Assert.Equal(2, quota.ResetRequestsSeconds);
        Assert.Equal(15, quota.ResetTokensSeconds);
        Assert.Equal("Nominal", quota.Status);
    }

    [Fact]
    public void Ledger_RecordThrottleEvent_SetsThrottledStatus()
    {
        var ledger = new InMemoryAiUsageAndQuotaLedger();

        ledger.RecordThrottleEvent(
            agentName: "ChatIntakeAgent",
            provider: "AzureOpenAI",
            model: "gpt-4o",
            retryAfter: TimeSpan.FromSeconds(25),
            reason: "HTTP 429 RateLimitReached"
        );

        var quota = ledger.GetQuotaStatus("AzureOpenAI", "gpt-4o");
        Assert.True(quota.IsThrottled);
        Assert.True(quota.RetryAfterSeconds >= 20);
        Assert.Equal("Throttled", quota.Status);
    }

    [Fact]
    public async Task QuotaTrackingChatClient_AttributesUsageToAmbientAgent()
    {
        var ledger = new InMemoryAiUsageAndQuotaLedger();
        var innerClient = new MockChatClient();
        var trackingClient = new QuotaTrackingChatClient(innerClient, ledger, NullLogger<QuotaTrackingChatClient>.Instance);

        var messages = new List<ChatMessage> { new(ChatRole.User, "Scaffolding guardrail missing on deck 5") };

        // Execute within ambient scope for FieldIntakeAgent
        using (AgentCallingContext.BeginScope("FieldIntakeAgent"))
        {
            var response = await trackingClient.GetResponseAsync(messages);
            Assert.NotNull(response);
        }

        var breakdown = ledger.GetAgentBreakdown();
        Assert.True(breakdown.ContainsKey("FieldIntakeAgent"));
        Assert.Equal(1, breakdown["FieldIntakeAgent"].TotalCalls);
        Assert.True(breakdown["FieldIntakeAgent"].TotalTokens > 0);
    }

    [Fact]
    public async Task QuotaTrackingChatClient_ThrowsWhenThrottled()
    {
        var ledger = new InMemoryAiUsageAndQuotaLedger();
        ledger.RecordThrottleEvent("AnyAgent", "AzureOpenAI", "gpt-4o", TimeSpan.FromSeconds(30));

        var innerClient = new MockChatClient();
        var trackingClient = new QuotaTrackingChatClient(innerClient, ledger, NullLogger<QuotaTrackingChatClient>.Instance);

        var messages = new List<ChatMessage> { new(ChatRole.User, "Hello") };

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            trackingClient.GetResponseAsync(messages, new ChatOptions { ModelId = "gpt-4o" })
        );

        Assert.Contains("Rate limit cooldown active", ex.Message);
    }
}
