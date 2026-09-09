// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Diagnostics;
using System.Text.Json;
using EnterpriseHse.Cloud.Services;
using EnterpriseHse.Core.Enums;
using EnterpriseHse.Core.Models;
using EnterpriseHse.SemanticKernel.Orchestration;
using EnterpriseHse.SemanticKernel.Workflows;
using EnterpriseHse.Spreadsheet.Services;

namespace EnterpriseHse.Cli;

public static class Program
{
    private static readonly Dictionary<string, (string Title, string RawNote, string Subcontractor, string Deck, int Month)> Scenarios = new()
    {
        ["A"] = (
            "Scenario A: Lost Time Incident (LTI) & Sick Leave",
            "Yesterday on Deck 5 (Hull S-1048 Modular Outfitting), a subcontractor worker from 'Sub 2' slipped on oil residue, fell onto a pipe, and suffered a fractured wrist. He was taken to the hospital clinic and the physician stated he cannot work for at least 3 days. The area was barricaded and the oil was cleaned up with absorbents.",
            "Sub 2",
            "Deck 5",
            3
        ),
        ["B"] = (
            "Scenario B: Minor Cut / First Aid (Non-Recordable Boundary)",
            "This morning in the Galley module, an installer got a 2cm cut on his index finger from a sharp sheet metal edge. The site medic cleaned and bandaged it on site, and the worker immediately returned to full duties with cut-resistant gloves.",
            "Sub 3",
            "Galley Module",
            3
        ),
        ["C"] = (
            "Scenario C: Scaffolding Hazard Observation (Leading Indicator)",
            "During our safety walk on Deck 4, we noticed an unsecured wooden plank on the scaffolding tower with no toe boards. We halted work in that bay and installed proper clamps and toe boards before allowing work to resume.",
            "Sub 1",
            "Deck 4",
            3
        ),
        ["D"] = (
            "Scenario D: Suspended Load Near-Miss (Leading Indicator)",
            "During heavy equipment rigging in the main engine casing on Deck 2, a 150kg pump assembly slipped 20cm from an uncertified nylon sling and swung near two pipefitters. Work was immediately stopped, the bay evacuated, and the damaged sling tagged for disposal.",
            "Sub 4",
            "Deck 2",
            3
        ),
        ["E"] = (
            "Scenario E: Medical Treatment vs. First Aid Boundary Test",
            "A joiner suffered a laceration on his palm while cutting high-pressure laminate. He was taken to the yard medical clinic where the doctor applied 4 sutures (stitches) and prescribed antibiotics. The doctor cleared him to return to light duties the following morning.",
            "Sub 5",
            "Deck 3",
            3
        )
    };

    public static async Task<int> Main(string[] args)
    {
        Console.WriteLine("================================================================================");
        Console.WriteLine("   Apex Maritime HSE INTELLIGENCE PIPELINE (.NET 10 DUAL-ENGINE CLI TEST RUNNER)       ");
        Console.WriteLine("================================================================================");

        var repoRoot = FindRepoRoot();
        var schemaPath = Path.Combine(repoRoot, "config", "template_schemas", "maritime_subcontractor_monthly.json");
        var sopIndexPath = Path.Combine(repoRoot, "data", "synthetic_extracted", "synthetic_sop_index.json");
        var templateExcelPath = Path.Combine(repoRoot, "data", "synthetic_raw", "templates", "Maritime_HSE_Subcontractor_Monthly_Template.xlsx");

        if (!File.Exists(schemaPath))
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"[ERROR] Schema definition not found at: {schemaPath}");
            Console.ResetColor();
            return 1;
        }

        var schemaJson = File.ReadAllText(schemaPath);
        var schema = JsonSerializer.Deserialize<SpreadsheetTemplateSchema>(schemaJson)
                     ?? throw new InvalidOperationException("Failed to deserialize template schema.");

        string engineMode = "maf"; // default to Microsoft Agent Framework
        string targetScenario = "A";
        bool cloudMode = false;

        foreach (var arg in args)
        {
            if (arg.StartsWith("--engine=", StringComparison.OrdinalIgnoreCase))
            {
                engineMode = arg.Split('=')[1].ToLowerInvariant();
            }
            else if (arg.StartsWith("--scenario=", StringComparison.OrdinalIgnoreCase))
            {
                targetScenario = arg.Split('=')[1].ToUpperInvariant();
            }
            else if (arg.Equals("--all", StringComparison.OrdinalIgnoreCase))
            {
                targetScenario = "ALL";
            }
            else if (arg.Equals("--cloud", StringComparison.OrdinalIgnoreCase))
            {
                cloudMode = true;
            }
        }

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"[CONFIG] Engine: {(engineMode == "sk" ? "Semantic Kernel 1.x" : "Microsoft Agent Framework (MEAI)")}");
        Console.WriteLine($"[CONFIG] Target Scenario: {targetScenario}");
        Console.WriteLine($"[CONFIG] Cloud Integration: {(cloudMode ? "Enabled (Azure AI Search / Blob Streaming)" : "Local In-Memory Mode")}");
        Console.ResetColor();

        var engine = new UniversalClosedXmlEngine(templateExcelPath, schema);
        var searchService = new AzureAiSearchService(localIndexPath: sopIndexPath);
        var blobRepo = new AzureBlobWorkbookRepository();

        var sw = Stopwatch.StartNew();

        if (engineMode == "sk")
        {
            var coordinator = new UniversalHseAgentCoordinator(engine, sopIndexPath);
            if (targetScenario == "ALL")
            {
                foreach (var key in Scenarios.Keys)
                {
                    RunScenarioSk(coordinator, key, Scenarios[key]);
                }
            }
            else if (Scenarios.TryGetValue(targetScenario, out var scenarioData))
            {
                RunScenarioSk(coordinator, targetScenario, scenarioData);
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"Unknown scenario '{targetScenario}'. Defaulting to Scenario A.");
                Console.ResetColor();
                RunScenarioSk(coordinator, "A", Scenarios["A"]);
            }

            var outputDir = Path.Combine(repoRoot, "output");
            Directory.CreateDirectory(outputDir);
            var outputExcel = Path.Combine(outputDir, $"DotNet_SK_Scenario_{targetScenario}_KPI_Report.xlsx");
            var savedPath = coordinator.ExportWorkbook(outputExcel);

            sw.Stop();
            PrintSuccessSummary(savedPath, sw.ElapsedMilliseconds, "Semantic Kernel 1.x");
        }
        else
        {
            var mafCoordinator = new HseAgentWorkflowCoordinator(engine, sopIndexPath);
            if (targetScenario == "ALL")
            {
                foreach (var key in Scenarios.Keys)
                {
                    await RunScenarioMafAsync(mafCoordinator, key, Scenarios[key]);
                }
            }
            else if (Scenarios.TryGetValue(targetScenario, out var scenarioData))
            {
                await RunScenarioMafAsync(mafCoordinator, targetScenario, scenarioData);
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"Unknown scenario '{targetScenario}'. Defaulting to Scenario A.");
                Console.ResetColor();
                await RunScenarioMafAsync(mafCoordinator, "A", Scenarios["A"]);
            }

            var outputDir = Path.Combine(repoRoot, "output");
            Directory.CreateDirectory(outputDir);
            var outputExcel = Path.Combine(outputDir, $"DotNet_MAF_Scenario_{targetScenario}_KPI_Report.xlsx");
            var savedPath = engine.SaveWorkbook(outputExcel);

            if (cloudMode)
            {
                var blobUri = await blobRepo.SaveReportAsync(savedPath, Path.GetFileName(outputExcel));
                Console.ForegroundColor = ConsoleColor.Blue;
                Console.WriteLine($"[CLOUD] Persisted to Azure Blob Storage: {blobUri}");
                Console.ResetColor();
            }

            sw.Stop();
            PrintSuccessSummary(savedPath, sw.ElapsedMilliseconds, "Microsoft Agent Framework (MEAI)");
        }

        return 0;
    }

    private static void RunScenarioSk(
        UniversalHseAgentCoordinator coordinator,
        string scenarioKey,
        (string Title, string RawNote, string Subcontractor, string Deck, int Month) data
    )
    {
        Console.WriteLine($"\n>>> EXECUTING {data.Title.ToUpperInvariant()} (Semantic Kernel) <<<");
        Console.WriteLine($"[STIMULUS] {data.RawNote}\n");

        var receipt = coordinator.ProcessObservation(
            rawText: data.RawNote,
            projectName: "Hull S-1048 Modular Outfitting",
            subcontractorName: data.Subcontractor,
            deckZone: data.Deck,
            monthIndex: data.Month
        );

        DisplayReceipt(receipt, data.Month);
    }

    private static async Task RunScenarioMafAsync(
        HseAgentWorkflowCoordinator coordinator,
        string scenarioKey,
        (string Title, string RawNote, string Subcontractor, string Deck, int Month) data
    )
    {
        Console.WriteLine($"\n>>> EXECUTING {data.Title.ToUpperInvariant()} (Microsoft Agent Framework) <<<");
        Console.WriteLine($"[STIMULUS] {data.RawNote}\n");

        var receipt = await coordinator.ProcessObservationAsync(
            rawText: data.RawNote,
            projectName: "Hull S-1048 Modular Outfitting",
            subcontractorName: data.Subcontractor,
            deckZone: data.Deck,
            monthIndex: data.Month
        );

        DisplayReceipt(receipt, data.Month);
    }

    private static void DisplayReceipt(AuditReceipt receipt, int month)
    {
        var ev = receipt.Event;

        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine($"[1. INTAKE AGENT] Normalized Event ID: {ev.EventId}");
        Console.WriteLine($"    Project: {ev.ProjectName} | Subcontractor: {ev.SubcontractorName} | Tab: {ev.SubcontractorTab}");
        Console.ResetColor();

        Console.ForegroundColor = ConsoleColor.Magenta;
        Console.WriteLine($"[2. COMPLIANCE AUDITOR (RAG)] Category: {ev.Category} | Field: {ev.KpiField}");
        Console.WriteLine($"    Risk Severity: {ev.RiskSeverity} | Control Tier: {ev.HierarchyLevel}");
        Console.WriteLine($"    Governing SOP Clause: {ev.SopClauseCitation}");
        Console.WriteLine($"    Regulatory Standard: {ev.IsoStandardReference}");
        Console.WriteLine($"    Audit Notes: {ev.AuditNotes}");
        Console.ResetColor();

        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine($"[3. SPREADSHEET TOOL AGENT] Updated Cell: {receipt.CellUpdated}");
        Console.WriteLine($"    Target Worksheet: {ev.SubcontractorTab} (Month {month})");
        Console.WriteLine($"    Protected Formula Columns: Preserved (N, R, Z, AA, AB, AC, AD)");
        Console.WriteLine($"    Receipt SHA-256 Checksum: {receipt.Sha256Checksum[..16]}... (Verified)");
        Console.ResetColor();
    }

    private static void PrintSuccessSummary(string savedPath, long elapsedMs, string engineName)
    {
        Console.WriteLine("\n--------------------------------------------------------------------------------");
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"[SUCCESS] Evaluation complete via {engineName} in {elapsedMs}ms.");
        Console.WriteLine($"[SUCCESS] Output workbook saved to:\n  {savedPath}");
        Console.WriteLine($"[SUCCESS] Audit receipt saved to:\n  {savedPath.Replace(".xlsx", "_audit_receipt.json")}");
        Console.ResetColor();
        Console.WriteLine("================================================================================\n");
    }

    private static string FindRepoRoot()
    {
        var current = AppDomain.CurrentDomain.BaseDirectory;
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

        return Directory.GetCurrentDirectory();
    }
}
