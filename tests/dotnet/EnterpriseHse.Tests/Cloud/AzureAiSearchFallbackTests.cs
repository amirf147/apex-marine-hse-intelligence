// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Diagnostics;
using System.Text.Json;
using EnterpriseHse.Cloud.Services;
using EnterpriseHse.Cloud.Telemetry;
using EnterpriseHse.Core.Enums;
using EnterpriseHse.Core.Models;
using FluentAssertions;
using Xunit;

namespace EnterpriseHse.Tests.Cloud;

public class AzureAiSearchFallbackTests : IDisposable
{
    private readonly string _tempOutputDir;
    private readonly string _sopIndexPath;

    public AzureAiSearchFallbackTests()
    {
        _tempOutputDir = Path.Combine(Path.GetTempPath(), "EnterpriseHse_CloudTests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempOutputDir);

        var repoRoot = FindRepoRoot();
        var synthPath = Path.Combine(repoRoot, "data", "synthetic_extracted", "synthetic_sop_index.json");
        var legacyPath = Path.Combine(repoRoot, "data", "extracted", "sop_chunk_index.json");
        _sopIndexPath = File.Exists(synthPath) ? synthPath : legacyPath;
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempOutputDir))
        {
            try { Directory.Delete(_tempOutputDir, true); } catch { /* Ignore */ }
        }
    }

    [Fact]
    public void AzureAiSearchService_Should_Load_Fallback_Chunks_Offline()
    {
        // Arrange & Act
        var searchService = new AzureAiSearchService(localIndexPath: _sopIndexPath);

        // Assert
        searchService.IsCloudEnabled.Should().BeFalse();
        searchService.LocalFallbackChunkCount.Should().BeGreaterThan(0);
    }

    [Theory]
    [InlineData("fractured wrist slip and fall")]
    [InlineData("scaffolding toe boards and guardrails")]
    [InlineData("first aid cuts and minor injuries")]
    public async Task AzureAiSearchService_Should_Retrieve_Relevant_Sop_Chunks(string query)
    {
        // Arrange
        var searchService = new AzureAiSearchService(localIndexPath: _sopIndexPath);

        // Act
        var results = await searchService.SearchAsync(query, topK: 3);

        // Assert
        results.Should().NotBeEmpty();
        results.Count.Should().BeInRange(1, 3);
        results.Should().Contain(c => c.DocumentTitle.Contains("HSE") || c.ClauseCitation.Contains("HSE") || c.DocumentTitle.Contains("APEX") || c.ClauseCitation.Contains("APEX"));
    }

    [Fact]
    public async Task AzureBlobWorkbookRepository_Should_Save_Receipt_Locally()
    {
        // Arrange
        var repo = new AzureBlobWorkbookRepository();

        var safetyEvent = new ValidatedSafetyEvent(
            EventId: "EVT-TEST-001",
            ObservationId: "OBS-TEST-001",
            ProjectName: "Hull S-1048 Modular Outfitting",
            SubcontractorName: "Sub 2",
            SubcontractorTab: "Sub 2",
            YearIndex: 1,
            MonthIndex: 3,
            Category: IndicatorCategory.Lagging,
            KpiField: "lost_time_incidents",
            RiskSeverity: RiskSeverity.High,
            SopClauseCitation: "APEX-SOP-001 §4.4.4",
            HierarchyLevel: HierarchyOfControls.EngineeringControls,
            IsoStandardReference: "ISO 45001:2018 §6.1.2",
            AuditNotes: "Recorded via offline test"
        );

        var receipt = new AuditReceipt(
            ReceiptId: "RCP-TEST-001",
            Timestamp: DateTimeOffset.UtcNow.ToString("O"),
            OrganizationId: "APEX-EPC",
            Event: safetyEvent,
            TargetWorkbook: "APEX-SOP-001_Test.xlsx",
            CellUpdated: "S8",
            Sha256Checksum: "sample-sha256-checksum-12345"
        );

        // Act
        var savedPath = await repo.SaveReceiptAsync(receipt, "test_receipt.json", _tempOutputDir);

        // Assert
        File.Exists(savedPath).Should().BeTrue();
        var json = await File.ReadAllTextAsync(savedPath);
        json.Should().Contain("RCP-TEST-001");
        json.Should().Contain("lost_time_incidents");
        json.Should().Contain("sample-sha256-checksum-12345");
    }

    [Fact]
    public async Task AzureBlobWorkbookRepository_Should_Save_Report_Bytes_Locally()
    {
        // Arrange
        var repo = new AzureBlobWorkbookRepository();
        var testBytes = System.Text.Encoding.UTF8.GetBytes("PK_MOCK_EXCEL_BYTES");

        // Act
        var savedPath = await repo.SaveReportBytesAsync(testBytes, "test_report.xlsx", _tempOutputDir);

        // Assert
        File.Exists(savedPath).Should().BeTrue();
        var readBytes = await File.ReadAllBytesAsync(savedPath);
        readBytes.Should().Equal(testBytes);
    }

    [Fact]
    public async Task ComplianceRagPlugin_WithSearchService_Should_Delegate_To_SearchService()
    {
        // Arrange
        var searchService = new AzureAiSearchService(localIndexPath: _sopIndexPath);
        var plugin = new EnterpriseHse.SemanticKernel.Plugins.ComplianceRagPlugin(searchService);

        // Act
        var resultJson = await plugin.QuerySopClausesAsync("first aid laceration treatment", limit: 2);

        // Assert
        resultJson.Should().NotBeNullOrWhiteSpace();
        resultJson.Should().Match(s => s.Contains("HSE") || s.Contains("APEX"));
    }

    [Fact]
    public void HseChatClientFactory_Should_Default_To_MockChatClient_When_No_Env_Vars()
    {
        // Act
        var chatClient = EnterpriseHse.SemanticKernel.Agents.HseChatClientFactory.CreateChatClient();

        // Assert
        chatClient.Should().NotBeNull();
        chatClient.Should().BeOfType<EnterpriseHse.SemanticKernel.Agents.MockChatClient>();
    }

    [Fact]
    public void HseTelemetrySource_Should_Create_Valid_Activity_Spans()
    {
        // Arrange
        using var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == HseTelemetrySource.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData
        };
        ActivitySource.AddActivityListener(listener);

        // Act & Assert Intake Span
        using (var span = HseTelemetrySource.StartIntakeSpan("OBS-001", "Hull S-1048 Modular Outfitting"))
        {
            span.Should().NotBeNull();
            span!.GetTagItem("hse.observation.id").Should().Be("OBS-001");
            span.GetTagItem("hse.project.name").Should().Be("Hull S-1048 Modular Outfitting");
        }

        // Act & Assert Spreadsheet Span
        using (var span = HseTelemetrySource.StartSpreadsheetSpan("Sub 2", "S8", "lost_time_incidents"))
        {
            span.Should().NotBeNull();
            span!.GetTagItem("hse.spreadsheet.tab").Should().Be("Sub 2");
            span.GetTagItem("hse.spreadsheet.cell").Should().Be("S8");
            span.GetTagItem("hse.spreadsheet.kpi_field").Should().Be("lost_time_incidents");
        }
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
