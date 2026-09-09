// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.Extensions.AI;

namespace EnterpriseHse.SemanticKernel.Agents;

/// <summary>
/// Deterministic offline IChatClient implementation for local testing, CI validation,
/// and headless scenario simulation without external API calls or billing costs.
/// </summary>
public sealed class MockChatClient : IChatClient
{
    private readonly Func<IEnumerable<ChatMessage>, ChatOptions?, string>? _responseGenerator;

    public ChatClientMetadata Metadata { get; } = new("MockChatClient", new Uri("http://localhost/mock"), "mock-model-1.0");

    public MockChatClient(Func<IEnumerable<ChatMessage>, ChatOptions?, string>? responseGenerator = null)
    {
        _responseGenerator = responseGenerator;
    }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> chatMessages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default
    )
    {
        string replyText;

        if (_responseGenerator != null)
        {
            replyText = _responseGenerator(chatMessages, options);
        }
        else
        {
            var lastUserMessage = chatMessages.LastOrDefault(m => m.Role == ChatRole.User)?.Text ?? string.Empty;
            replyText = GenerateDefaultResponse(lastUserMessage, options);
        }

        var responseMessage = new ChatMessage(ChatRole.Assistant, replyText);
        var response = new ChatResponse(responseMessage)
        {
            ModelId = "mock-model-1.0",
            FinishReason = ChatFinishReason.Stop
        };

        return Task.FromResult(response);
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> chatMessages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default
    )
    {
        var response = await GetResponseAsync(chatMessages, options, cancellationToken);
        yield return new ChatResponseUpdate(ChatRole.Assistant, response.Text)
        {
            FinishReason = ChatFinishReason.Stop
        };
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        if (serviceType == typeof(ChatClientMetadata))
        {
            return Metadata;
        }
        return null;
    }

    public void Dispose()
    {
        // No unmanaged resources
    }

    private static string GenerateDefaultResponse(string input, ChatOptions? options)
    {
        if (input.Contains("fractured wrist", StringComparison.OrdinalIgnoreCase) ||
            input.Contains("slipped on oil", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                observation_id = "OBS-MOCK-001",
                project_name = "Hull S-1048 Modular Outfitting",
                subcontractor_name = "Sub 2",
                deck_zone = "Deck 5",
                indicator_category = "Lagging",
                kpi_field = "lost_time_incidents",
                incident_count = 1,
                sick_leave_days = 3,
                sop_clause = "APEX-SOP-001 §4.4.4",
                iso_standard = "ISO 45001:2018 §6.1.2",
                hierarchy_tier = "EngineeringControls",
                summary = "Lost Time Incident recorded with 3 days sick leave on Deck 5."
            });
        }

        if (input.Contains("cut", StringComparison.OrdinalIgnoreCase) &&
            input.Contains("medic", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                observation_id = "OBS-MOCK-002",
                project_name = "Hull S-1048 Modular Outfitting",
                subcontractor_name = "Sub 3",
                deck_zone = "Galley Module",
                indicator_category = "Lagging",
                kpi_field = "first_aid",
                incident_count = 1,
                sick_leave_days = 0,
                sop_clause = "APEX-SOP-001 §4.4.1",
                iso_standard = "ISO 45001:2018 §8.1.2",
                hierarchy_tier = "PPE",
                summary = "First Aid case treated by site medic; non-recordable boundary."
            });
        }

        if (input.Contains("scaffolding", StringComparison.OrdinalIgnoreCase) ||
            input.Contains("toe boards", StringComparison.OrdinalIgnoreCase))
        {
            return JsonSerializer.Serialize(new
            {
                observation_id = "OBS-MOCK-003",
                project_name = "Hull S-1048 Modular Outfitting",
                subcontractor_name = "Sub 1",
                deck_zone = "Deck 4",
                indicator_category = "Leading",
                kpi_field = "hazard_observation",
                incident_count = 1,
                sick_leave_days = 0,
                sop_clause = "APEX-SOP-001 §4.3.5",
                iso_standard = "ISO 45001:2018 §8.1.2",
                hierarchy_tier = "EngineeringControls",
                summary = "Proactive hazard observation on scaffolding planks."
            });
        }

        return "Processed safety observation successfully.";
    }
}
