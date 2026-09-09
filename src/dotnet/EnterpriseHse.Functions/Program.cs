// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json;
using EnterpriseHse.Cloud.Services;
using EnterpriseHse.Core.Interfaces;
using EnterpriseHse.Core.Models;
using EnterpriseHse.SemanticKernel.Agents;
using EnterpriseHse.SemanticKernel.Workflows;
using EnterpriseHse.Spreadsheet.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var host = new HostBuilder()
    .ConfigureFunctionsWebApplication()
    .ConfigureServices((context, services) =>
    {
        services.AddApplicationInsightsTelemetryWorkerService();
        services.ConfigureFunctionsApplicationInsights();

        // Register Template Schema & Spreadsheet Engine
        services.AddSingleton<ISpreadsheetEngine>(sp =>
        {
            var repoRoot = FindRepoRoot();
            var schemaPath = Path.Combine(repoRoot, "config", "template_schemas", "maritime_subcontractor_monthly.json");

            SpreadsheetTemplateSchema? schema = null;
            if (File.Exists(schemaPath))
            {
                var json = File.ReadAllText(schemaPath);
                schema = JsonSerializer.Deserialize<SpreadsheetTemplateSchema>(json);
            }

            var excelTemplatePath = Path.Combine(
                repoRoot,
                "data",
                "synthetic_raw",
                "templates",
                "Maritime_HSE_Subcontractor_Monthly_Template.xlsx"
            );
            return new UniversalClosedXmlEngine(File.Exists(excelTemplatePath) ? excelTemplatePath : null, schema);
        });

        // Register Azure Cloud Services (with automatic local fallbacks)
        services.AddSingleton<ISopSearchService>(sp =>
        {
            var endpoint = Environment.GetEnvironmentVariable("AzureAiSearchEndpoint");
            var apiKey = Environment.GetEnvironmentVariable("AzureAiSearchApiKey");
            var indexName = Environment.GetEnvironmentVariable("AzureAiSearchIndexName") ?? "apex-sop-index";
            return new AzureAiSearchService(endpoint, apiKey, indexName);
        });

        services.AddSingleton<IWorkbookRepository>(sp =>
        {
            var connectionString = Environment.GetEnvironmentVariable("AzureBlobStorageConnectionString");
            return new AzureBlobWorkbookRepository(connectionString);
        });

        // Register Centralized AI Usage & Quota Ledger
        services.AddSingleton<IAiUsageAndQuotaLedger, EnterpriseHse.SemanticKernel.Telemetry.InMemoryAiUsageAndQuotaLedger>();

        // Register IChatClient (Wrapped in QuotaTrackingChatClient decorator)
        services.AddSingleton<IChatClient>(sp =>
        {
            var innerClient = HseChatClientFactory.CreateChatClient();
            var ledger = sp.GetRequiredService<IAiUsageAndQuotaLedger>();
            var logger = sp.GetRequiredService<ILogger<EnterpriseHse.SemanticKernel.Telemetry.QuotaTrackingChatClient>>();
            return new EnterpriseHse.SemanticKernel.Telemetry.QuotaTrackingChatClient(innerClient, ledger, logger);
        });

        // Register Multi-Agent Coordinator (Microsoft Agent Framework)
        services.AddSingleton<IHseAgentCoordinator>(sp =>
        {
            var engine = sp.GetRequiredService<ISpreadsheetEngine>();
            var searchService = sp.GetRequiredService<ISopSearchService>();
            var chatClient = sp.GetRequiredService<IChatClient>();
            return new HseAgentWorkflowCoordinator(engine, searchService, chatClient);
        });
    })
    .ConfigureLogging(logging =>
    {
        logging.SetMinimumLevel(LogLevel.Information);
    })
    .Build();

host.Run();

static string FindRepoRoot()
{
    var current = AppContext.BaseDirectory;
    while (!string.IsNullOrEmpty(current))
    {
        if (Directory.Exists(Path.Combine(current, "config")) && Directory.Exists(Path.Combine(current, "data")))
        {
            return current;
        }
        var parent = Directory.GetParent(current);
        if (parent == null) break;
        current = parent.FullName;
    }
    return Environment.CurrentDirectory;
}
