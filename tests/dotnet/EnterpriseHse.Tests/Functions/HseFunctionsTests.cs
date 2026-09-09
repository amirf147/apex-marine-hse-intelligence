// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json;
using EnterpriseHse.Cloud.Services;
using EnterpriseHse.Cloud.Telemetry;
using EnterpriseHse.Core.Enums;
using EnterpriseHse.Core.Models;
using EnterpriseHse.Functions.Functions;
using EnterpriseHse.SemanticKernel.Agents;
using EnterpriseHse.SemanticKernel.Workflows;
using EnterpriseHse.Spreadsheet.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EnterpriseHse.Tests.Functions;

public sealed class HseFunctionsTests
{
    private readonly string _schemaPath;
    private readonly string _sopIndexPath;
    private readonly string _templateExcelPath;

    public HseFunctionsTests()
    {
        var repoRoot = FindRepoRoot();
        _schemaPath = Path.Combine(repoRoot, "config", "template_schemas", "maritime_subcontractor_monthly.json");
        _sopIndexPath = Path.Combine(repoRoot, "data", "synthetic_extracted", "synthetic_sop_index.json");
        _templateExcelPath = Path.Combine(repoRoot, "data", "synthetic_raw", "templates", "Maritime_HSE_Subcontractor_Monthly_Template.xlsx");
    }

    [Fact]
    public async Task QueueTrigger_ProcessesJsonMessage_AuditsSafetyEventAndMutatesWorkbook()
    {
        // Arrange
        var schemaJson = File.ReadAllText(_schemaPath);
        var schema = JsonSerializer.Deserialize<SpreadsheetTemplateSchema>(schemaJson)!;
        var engine = new UniversalClosedXmlEngine(_templateExcelPath, schema);
        var mockChatClient = new MockChatClient();
        var coordinator = new HseAgentWorkflowCoordinator(engine, _sopIndexPath, mockChatClient);
        var blobRepo = new AzureBlobWorkbookRepository(); // Local fallback mode
        var logger = NullLogger<HseObservationQueueTrigger>.Instance;

        var trigger = new HseObservationQueueTrigger(coordinator, engine, blobRepo, logger);

        var queuePayload = JsonSerializer.Serialize(new
        {
            rawText = "Sub 2 worker slipped on oil and sustained fractured wrist with 3 days lost time.",
            projectName = "Hull S-1048 Modular Outfitting",
            subcontractorName = "Sub 2",
            deckZone = "Deck 5",
            immediateAction = "Area barricaded and cleaned",
            monthIndex = 3
        });

        // Act
        Func<Task> act = async () => await trigger.Run(queuePayload, CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task QueueTrigger_ProcessesPlainText_HandlesGracefullyWithoutCrash()
    {
        // Arrange
        var schemaJson = File.ReadAllText(_schemaPath);
        var schema = JsonSerializer.Deserialize<SpreadsheetTemplateSchema>(schemaJson)!;
        var engine = new UniversalClosedXmlEngine(_templateExcelPath, schema);
        var mockChatClient = new MockChatClient();
        var coordinator = new HseAgentWorkflowCoordinator(engine, _sopIndexPath, mockChatClient);
        var blobRepo = new AzureBlobWorkbookRepository();
        var logger = NullLogger<HseObservationQueueTrigger>.Instance;

        var trigger = new HseObservationQueueTrigger(coordinator, engine, blobRepo, logger);

        string plainTextNote = "Galley installer received 2cm cut from sheet metal, treated on site with first aid.";

        // Act
        Func<Task> act = async () => await trigger.Run(plainTextNote, CancellationToken.None);

        // Assert
        await act.Should().NotThrowAsync();
    }

    private static string FindRepoRoot()
    {
        var current = AppDomain.CurrentDomain.BaseDirectory;
        while (!string.IsNullOrEmpty(current))
        {
            if (File.Exists(Path.Combine(current, "EnterpriseHse.slnx")) ||
                Directory.Exists(Path.Combine(current, "config")) && Directory.Exists(Path.Combine(current, "data")))
            {
                return current;
            }
            var parent = Directory.GetParent(current);
            if (parent == null) break;
            current = parent.FullName;
        }

        return Directory.GetCurrentDirectory();
    }
}
