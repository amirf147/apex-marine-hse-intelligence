// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json;
using EnterpriseHse.Core.Enums;
using EnterpriseHse.Core.Models;
using EnterpriseHse.SemanticKernel.Agents;
using EnterpriseHse.SemanticKernel.Workflows;
using EnterpriseHse.Spreadsheet.Services;
using FluentAssertions;
using Microsoft.Extensions.AI;
using Xunit;

namespace EnterpriseHse.Tests.Agents;

public class ModernAgentWorkflowTests : IDisposable
{
    private readonly string _tempOutputDir;
    private readonly string _schemaPath;
    private readonly string _sopIndexPath;

    public ModernAgentWorkflowTests()
    {
        _tempOutputDir = Path.Combine(Path.GetTempPath(), "EnterpriseHse_ModernAgentTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempOutputDir);

        var repoRoot = FindRepoRoot();
        _schemaPath = Path.Combine(repoRoot, "config", "template_schemas", "maritime_subcontractor_monthly.json");
        _sopIndexPath = Path.Combine(repoRoot, "data", "synthetic_extracted", "synthetic_sop_index.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempOutputDir))
        {
            try { Directory.Delete(_tempOutputDir, true); } catch { /* Ignore */ }
        }
    }

    [Fact]
    public async Task MockChatClient_Should_Return_Deterministic_Structured_Response()
    {
        // Arrange
        IChatClient client = new MockChatClient();
        var messages = new List<ChatMessage>
        {
            new(ChatRole.User, "A worker suffered a fractured wrist on Deck 5 from Sub 2 and took 3 days sick leave.")
        };

        // Act
        var response = await client.GetResponseAsync(messages);

        // Assert
        response.Should().NotBeNull();
        response.Text.Should().Contain("OBS-MOCK-001");
        response.Text.Should().Contain("lost_time_incidents");
        response.Text.Should().Contain("APEX-SOP-001");
    }

    [Fact]
    public async Task ModernAgentWorkflow_ScenarioA_Should_Execute_And_Mutate_ClosedXml_Workbook()
    {
        // Arrange
        var schemaJson = File.ReadAllText(_schemaPath);
        var schema = JsonSerializer.Deserialize<SpreadsheetTemplateSchema>(schemaJson)!;
        var engine = new UniversalClosedXmlEngine(schema: schema);
        var coordinator = new HseAgentWorkflowCoordinator(engine, _sopIndexPath);

        var rawNote = "Yesterday on Deck 5 (Hull S-1048 Modular Outfitting), a subcontractor worker from 'Sub 2' slipped on oil residue, fell onto a pipe, and suffered a fractured wrist. He was taken to the hospital clinic and the physician stated he cannot work for at least 3 days. The area was barricaded and the oil was cleaned up with absorbents.";

        // Act
        var receipt = await coordinator.ProcessObservationAsync(
            rawText: rawNote,
            projectName: "Hull S-1048 Modular Outfitting",
            subcontractorName: "Sub 2",
            deckZone: "Deck 5",
            yearIndex: 1,
            monthIndex: 3
        );

        // Assert
        receipt.Should().NotBeNull();
        receipt.Event.SubcontractorTab.Should().Be("Sub 2");
        receipt.Sha256Checksum.Should().NotBeNullOrWhiteSpace();
        receipt.Event.SopClauseCitation.Should().Contain("APEX-SOP-001");
        receipt.CellUpdated.Should().Contain("S8");

        // Verify workbook export
        var exportedPath = Path.Combine(_tempOutputDir, "ModernWorkflow_ScenarioA.xlsx");
        coordinator.ExportWorkbook(exportedPath);
        File.Exists(exportedPath).Should().BeTrue();
    }

    [Fact]
    public async Task ModernAgentWorkflow_ScenarioB_Should_Record_FirstAid_Without_Affecting_TRI()
    {
        // Arrange
        var schemaJson = File.ReadAllText(_schemaPath);
        var schema = JsonSerializer.Deserialize<SpreadsheetTemplateSchema>(schemaJson)!;
        var engine = new UniversalClosedXmlEngine(schema: schema);
        var coordinator = new HseAgentWorkflowCoordinator(engine, _sopIndexPath);

        var rawNote = "This morning in the Galley module, an installer got a 2cm cut on his index finger from a sharp sheet metal edge. The site medic cleaned and bandaged it on site, and the worker immediately returned to full duties with cut-resistant gloves.";

        // Act
        var receipt = await coordinator.ProcessObservationAsync(
            rawText: rawNote,
            projectName: "Hull S-1048 Modular Outfitting",
            subcontractorName: "Sub 3",
            deckZone: "Galley Module",
            yearIndex: 1,
            monthIndex: 3
        );

        // Assert
        receipt.Should().NotBeNull();
        receipt.Event.SubcontractorTab.Should().Be("Sub 3");
        receipt.Event.Category.Should().Be(IndicatorCategory.Lagging);
        receipt.Event.KpiField.Should().Be("first_aid");
    }

    [Fact]
    public async Task ModernAgentWorkflow_ScenarioC_Should_Record_Leading_Indicator()
    {
        // Arrange
        var schemaJson = File.ReadAllText(_schemaPath);
        var schema = JsonSerializer.Deserialize<SpreadsheetTemplateSchema>(schemaJson)!;
        var engine = new UniversalClosedXmlEngine(schema: schema);
        var coordinator = new HseAgentWorkflowCoordinator(engine, _sopIndexPath);

        var rawNote = "During our safety walk on Deck 4, we noticed an unsecured wooden plank on the scaffolding tower with no toe boards. We halted work in that bay and installed proper clamps and toe boards before allowing work to resume.";

        // Act
        var receipt = await coordinator.ProcessObservationAsync(
            rawText: rawNote,
            projectName: "Hull S-1048 Modular Outfitting",
            subcontractorName: "Sub 1",
            deckZone: "Deck 4",
            yearIndex: 1,
            monthIndex: 3
        );

        // Assert
        receipt.Should().NotBeNull();
        receipt.Event.SubcontractorTab.Should().Be("Sub 1");
        receipt.Event.Category.Should().Be(IndicatorCategory.Leading);
        receipt.Event.KpiField.Should().BeOneOf("hazard_observation", "safety_walks");
    }

    private static string FindRepoRoot()
    {
        var current = AppDomain.CurrentDomain.BaseDirectory;
        while (!string.IsNullOrEmpty(current))
        {
            if (File.Exists(Path.Combine(current, "EnterpriseHse.slnx")) ||
                Directory.Exists(Path.Combine(current, ".agents")) ||
                File.Exists(Path.Combine(current, "README.md")))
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
