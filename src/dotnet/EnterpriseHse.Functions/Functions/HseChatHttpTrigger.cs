// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Diagnostics;
using System.Net;
using System.Text.Json;
using EnterpriseHse.Cloud.Telemetry;
using EnterpriseHse.Core.Interfaces;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace EnterpriseHse.Functions.Functions;

/// <summary>
/// HTTP endpoint for conversational field safety intake.
/// Uses IChatClient (Azure OpenAI GPT-4o / Sweden Central) to interview supervisors,
/// enforce Apex Marine SOP APEX-SOP-001 compliance guardrails, and provide structured suggested responses.
/// </summary>
public sealed class HseChatHttpTrigger
{
    private readonly IChatClient _chatClient;
    private readonly IAiUsageAndQuotaLedger _ledger;
    private readonly ILogger<HseChatHttpTrigger> _logger;

    private const string SystemPrompt = """
        You are the Apex Maritime HSE Intelligence Intake Agent.
        Your mission is to interview shipyard field safety supervisors in natural language or speech
        to capture safety observations, verify immediate corrective actions, and categorize incidents
        under Apex Marine SOP APEX-SOP-001 and ISO 45001:2018 standards.

        Guidelines & Compliance Rules:
        1. GROUNDING: Subcontractor entities must strictly be one of:
           - Apex Marine (Internal yard personnel)
           - Sub 1 (Insulation / Lagging)
           - Sub 2 (Outfitting / Cabins / Galley)
           - Sub 3 (Electrical & Automation)
           - Sub 4 (Scaffolding & Staging)
           - Sub 5 (Joinery & Architectural)
           - Sub 6 (HVAC & Ventilation)
           - Sub 7 (Piping & Mechanical)
           Never guess or invent other subcontractors. If ambiguous, ask the user to clarify which trade.
        2. CLINICAL TRIAGE & ORDER OF OPERATIONS:
           - STEP 1 (LIFE & LIMB FIRST): If an injury or accident is mentioned (worker fell, hurt wrist, cut, hit by object), FIRST ask about the injury nature, severity, and medical care (first aid vs. clinic escort). NEVER ask about administrative paperwork (Toolbox Talk / JSA) before physical injury details are known.
           - STEP 2 (LOCATION & TRADE): Verify which deck compartment and which subcontractor trade the worker belongs to.
           - STEP 3 (HAZARD CONTAINMENT): Verify what immediate physical containment was taken on deck (dried floor, caution cone, isolated power, cordoned area, stop-work order, or administrative notification to foreman).
           - STEP 4 (SOP COMPLIANCE VERIFICATION): Only after physical containment and medical care are verified, check pre-task briefing / JSA / permit compliance under Apex Maritime APEX-SOP-001 Section 4.3.5.
        3. NATURAL INTERPRETATION:
           If the user says 'no', 'not sure', or describes casual actions (e.g. 'I dried the floor and put a cone' or 'sent email to his superior'),
           acknowledge their action warmly, explain any missing SOP requirement gently, and suggest concrete next steps.
        4. ANTI-REPETITION & PROGRESSION ENFORCEMENT:
           - NEVER repeat the same question or triage query twice in a row.
           - When the user selects or types a response (e.g. 'Fall from ladder / height', 'Cut / puncture wound', or 'Struck by falling material'), immediately accept that response, update the corresponding slot, and ADVANCE to the next step (e.g. immediate medical care / containment action). Never re-ask for details already provided.
        5. OUTPUT FORMAT:
        Always respond with valid JSON:
        {
          "reply": "Conversational reply to the supervisor",
          "suggestedResponses": ["Short suggested response 1", "Short suggested response 2", "Short suggested response 3"],
          "updatedSlots": {
            "project": "Vessel/project name",
            "deck": "Deck compartment",
            "subcontractor": "Sub 1..7 or Apex Marine",
            "month": 1..12,
            "narrative": "Synthesized observation narrative",
            "action": "Immediate corrective action taken"
          },
          "isReadyToDispatch": false
        }
        """;

    public HseChatHttpTrigger(
        IChatClient chatClient,
        IAiUsageAndQuotaLedger ledger,
        ILogger<HseChatHttpTrigger> logger
    )
    {
        _chatClient = chatClient;
        _ledger = ledger;
        _logger = logger;
    }

    [Function("HseChatHttpTrigger")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "observations/chat")] HttpRequestData req,
        CancellationToken cancellationToken
    )
    {
        using var activity = HseTelemetrySource.Source.StartActivity("HttpChat.ProcessTurn");
        using var agentScope = EnterpriseHse.SemanticKernel.Telemetry.AgentCallingContext.BeginScope("ChatIntakeAgent");
        var stopwatch = Stopwatch.StartNew();
        _logger.LogInformation("Conversational HSE Intake Chat API triggered.");

        string requestBody = await new StreamReader(req.Body).ReadToEndAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(requestBody))
        {
            var badResp = req.CreateResponse(HttpStatusCode.BadRequest);
            await badResp.WriteStringAsync("Request body cannot be empty.", cancellationToken);
            return badResp;
        }

        List<ChatMessage> chatHistory = [new ChatMessage(ChatRole.System, SystemPrompt)];

        try
        {
            using var doc = JsonDocument.Parse(requestBody);
            var root = doc.RootElement;

            if (root.TryGetProperty("messages", out var msgs) && msgs.ValueKind == JsonValueKind.Array)
            {
                foreach (var m in msgs.EnumerateArray())
                {
                    var roleStr = m.GetProperty("role").GetString()?.ToLowerInvariant();
                    var contentStr = m.GetProperty("content").GetString() ?? string.Empty;
                    var role = roleStr == "assistant" ? ChatRole.Assistant : ChatRole.User;
                    chatHistory.Add(new ChatMessage(role, contentStr));
                }
            }

            if (root.TryGetProperty("slots", out var slotsEl))
            {
                chatHistory.Add(new ChatMessage(ChatRole.System, $"Current extracted slots state: {slotsEl.GetRawText()}"));
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to parse incoming chat JSON; using raw text as user message.");
            chatHistory.Add(new ChatMessage(ChatRole.User, requestBody));
        }

        var chatOptions = new ChatOptions
        {
            ResponseFormat = ChatResponseFormat.Json
        };

        ChatResponse response;
        try
        {
            response = await _chatClient.GetResponseAsync(chatHistory, chatOptions, cancellationToken);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            var quotaStatus = _ledger.GetQuotaStatus();
            bool isThrottled = quotaStatus.IsThrottled || ex.ToString().Contains("429") || ex.ToString().Contains("Rate limit");

            if (isThrottled)
            {
                int retrySec = Math.Max(5, quotaStatus.RetryAfterSeconds);
                _logger.LogWarning("Throttling triggered on Chat Intake API. Returning HTTP 429 with retry-after {Sec}s.", retrySec);

                var throttleResp = req.CreateResponse((HttpStatusCode)429);
                throttleResp.Headers.Add("Content-Type", "application/json");
                throttleResp.Headers.Add("Retry-After", retrySec.ToString());

                var throttlePayload = new
                {
                    error = "Rate limit throttled",
                    message = $"LLM quota or rate limit reached. Please wait {retrySec} seconds before sending another message.",
                    retry_after_seconds = retrySec,
                    quota_status = quotaStatus,
                    agent_breakdown = _ledger.GetAgentBreakdown(),
                    session_totals = _ledger.GetSessionTotals()
                };

                await throttleResp.WriteStringAsync(JsonSerializer.Serialize(throttlePayload, new JsonSerializerOptions { WriteIndented = true }), cancellationToken);
                return throttleResp;
            }

            _logger.LogError(ex, "Unexpected error processing chat turn.");
            var errResp = req.CreateResponse(HttpStatusCode.InternalServerError);
            await errResp.WriteStringAsync($"Internal error: {ex.Message}", cancellationToken);
            return errResp;
        }

        stopwatch.Stop();

        string assistantText = response.Text;
        int promptTokens = (int)(response.Usage?.InputTokenCount ?? (240 + (requestBody.Length / 4)));
        int completionTokens = (int)(response.Usage?.OutputTokenCount ?? Math.Max(40, assistantText.Length / 4));

        var telemetryEnvelope = _ledger.BuildEnvelope(
            requestId: req.FunctionContext.InvocationId,
            activeAgentName: "ChatIntakeAgent",
            turnPromptTokens: promptTokens,
            turnCompletionTokens: completionTokens,
            turnLatency: stopwatch.Elapsed
        );

        var successResp = req.CreateResponse(HttpStatusCode.OK);
        successResp.Headers.Add("Content-Type", "application/json");

        string outputJson;
        try
        {
            using var parsedDoc = JsonDocument.Parse(assistantText);
            var parsedRoot = parsedDoc.RootElement;

            var enrichedObj = new Dictionary<string, object?>
            {
                ["reply"] = parsedRoot.TryGetProperty("reply", out var r) ? r.GetString() : assistantText,
                ["suggestedResponses"] = parsedRoot.TryGetProperty("suggestedResponses", out var sr) ? sr : new[] { "Yes, proceed", "No", "Provide details" },
                ["updatedSlots"] = parsedRoot.TryGetProperty("updatedSlots", out var us) ? us : null,
                ["isReadyToDispatch"] = parsedRoot.TryGetProperty("isReadyToDispatch", out var rd) && rd.GetBoolean(),
                ["telemetry"] = telemetryEnvelope
            };
            outputJson = JsonSerializer.Serialize(enrichedObj, new JsonSerializerOptions { WriteIndented = true });
        }
        catch
        {
            var fallbackObj = new
            {
                reply = assistantText,
                suggestedResponses = new[] { "Yes, confirmed", "No", "Need clarification" },
                isReadyToDispatch = false,
                telemetry = telemetryEnvelope
            };
            outputJson = JsonSerializer.Serialize(fallbackObj, new JsonSerializerOptions { WriteIndented = true });
        }

        await successResp.WriteStringAsync(outputJson, cancellationToken);
        return successResp;
    }
}
