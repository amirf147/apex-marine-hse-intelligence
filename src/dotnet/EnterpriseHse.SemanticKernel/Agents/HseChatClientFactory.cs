// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using Azure;
using Azure.AI.OpenAI;
using Microsoft.Extensions.AI;
using OpenAI;

namespace EnterpriseHse.SemanticKernel.Agents;

/// <summary>
/// Dynamic factory for creating Microsoft.Extensions.AI IChatClient instances.
/// Supports Azure OpenAI, OpenAI direct, and deterministic MockChatClient fallback.
/// </summary>
public static class HseChatClientFactory
{
    public static IChatClient CreateChatClient(
        string? azureOpenAiEndpoint = null,
        string? azureOpenAiApiKey = null,
        string? azureOpenAiDeployment = null,
        string? openAiApiKey = null,
        string? openAiModel = null
    )
    {
        // 1. Check explicit or environment Azure OpenAI configuration
        var endpointStr = azureOpenAiEndpoint ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_ENDPOINT");
        var azureKey = azureOpenAiApiKey ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_API_KEY");
        var deployment = azureOpenAiDeployment 
            ?? Environment.GetEnvironmentVariable("AZURE_OPENAI_DEPLOYMENT") 
            ?? "gpt-4o";

        if (!string.IsNullOrWhiteSpace(endpointStr) && !string.IsNullOrWhiteSpace(azureKey))
        {
            var endpoint = new Uri(endpointStr);
            var azureClient = new AzureOpenAIClient(endpoint, new AzureKeyCredential(azureKey));
            return azureClient.GetChatClient(deployment).AsIChatClient();
        }

        // 2. Check explicit or environment direct OpenAI configuration
        var directKey = openAiApiKey ?? Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        var model = openAiModel ?? Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-4o-mini";

        if (!string.IsNullOrWhiteSpace(directKey))
        {
            var openAiClient = new OpenAIClient(directKey);
            return openAiClient.GetChatClient(model).AsIChatClient();
        }

        // 3. Zero-cost deterministic offline fallback
        return new MockChatClient();
    }
}
