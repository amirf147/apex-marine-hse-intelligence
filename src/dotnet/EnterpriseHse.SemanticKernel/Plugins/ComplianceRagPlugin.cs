// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.ComponentModel;
using System.Text.Json;
using System.Text.RegularExpressions;
using EnterpriseHse.Core.Enums;
using EnterpriseHse.Core.Interfaces;
using EnterpriseHse.Core.Models;
using Microsoft.SemanticKernel;

namespace EnterpriseHse.SemanticKernel.Plugins;

/// <summary>
/// Semantic Kernel Plugin for Regulatory SOP Compliance and ISO 45001 verification.
/// </summary>
public sealed class ComplianceRagPlugin
{
    private readonly List<SopClauseChunk> _chunks = [];
    private readonly string _indexPath;
    private readonly ISopSearchService? _searchService;

    public IReadOnlyList<SopClauseChunk> Chunks => _chunks;
    public ISopSearchService? SearchService => _searchService;

    public ComplianceRagPlugin(string? indexPath = null)
        : this(indexPath, searchService: null)
    {
    }

    public ComplianceRagPlugin(ISopSearchService searchService)
        : this(indexPath: null, searchService: searchService)
    {
    }

    public ComplianceRagPlugin(string? indexPath, ISopSearchService? searchService)
    {
        _searchService = searchService;
        _indexPath = indexPath ?? FindDefaultIndexPath();
        LoadIndex();
    }

    private void LoadIndex()
    {
        if (!File.Exists(_indexPath)) return;

        try
        {
            var json = File.ReadAllText(_indexPath);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("chunks", out var chunksElem))
            {
                foreach (var item in chunksElem.EnumerateArray())
                {
                    var chunk = JsonSerializer.Deserialize<SopClauseChunk>(item.GetRawText());
                    if (chunk != null)
                    {
                        _chunks.Add(chunk);
                    }
                }
            }
        }
        catch
        {
            // Graceful fallback if index is missing or corrupted
        }
    }

    [KernelFunction, Description("Searches corporate SOP semantic chunks and ISO 45001 standards using keyword and BM25-style relevance scoring.")]
    public string QuerySopClauses(
        [Description("Natural language safety query or incident description")] string query,
        [Description("Maximum number of relevant chunks to retrieve")] int limit = 3
    )
    {
        if (_searchService != null)
        {
            var searchResults = _searchService.SearchAsync(query, limit).GetAwaiter().GetResult();
            if (searchResults != null && searchResults.Count > 0)
            {
                return JsonSerializer.Serialize(searchResults, new JsonSerializerOptions { WriteIndented = true });
            }
        }

        var matched = SearchChunks(query, limit);
        return JsonSerializer.Serialize(matched, new JsonSerializerOptions { WriteIndented = true });
    }

    public async Task<string> QuerySopClausesAsync(
        string query,
        int limit = 3,
        CancellationToken cancellationToken = default
    )
    {
        if (_searchService != null)
        {
            var searchResults = await _searchService.SearchAsync(query, limit, cancellationToken);
            if (searchResults != null && searchResults.Count > 0)
            {
                return JsonSerializer.Serialize(searchResults, new JsonSerializerOptions { WriteIndented = true });
            }
        }

        var matched = SearchChunks(query, limit);
        return JsonSerializer.Serialize(matched, new JsonSerializerOptions { WriteIndented = true });
    }

    public List<SopClauseChunk> SearchChunks(string query, int limit = 3)
    {
        var terms = Regex.Matches(query.ToLowerInvariant(), @"\w+")
            .Select(m => m.Value)
            .ToHashSet();

        var scored = new List<(double Score, SopClauseChunk Chunk)>();

        foreach (var chunk in _chunks)
        {
            var contentLower = chunk.Content.ToLowerInvariant();
            var titleLower = chunk.SectionTitle.ToLowerInvariant();

            double score = 0;
            int contentMatches = 0;
            foreach (var term in terms)
            {
                if (contentLower.Contains(term))
                {
                    contentMatches++;
                    var tf = Math.Min(3, Regex.Matches(contentLower, Regex.Escape(term)).Count);
                    score += 3.0 + tf;
                }
                if (titleLower.Contains(term))
                {
                    score += 1.5;
                }
            }

            if (terms.Count > 0 && contentMatches == terms.Count)
            {
                score += 4.0; // Full query coverage bonus
            }

            if (score > 0)
            {
                scored.Add((score, chunk));
            }
        }

        return scored
            .OrderByDescending(s => s.Score)
            .Take(limit)
            .Select(s => s.Chunk)
            .ToList();
    }

    [KernelFunction, Description("Deterministically classifies a raw field observation against SOP criteria to generate a ValidatedSafetyEvent.")]
    public ValidatedSafetyEvent ClassifyObservation(
        [Description("Raw field observation model")] RawFieldObservation observation,
        [Description("Target subcontractor tab name (e.g. Sub 1)")] string targetTab = "Sub 1",
        [Description("Project reporting year index (1..3)")] int yearIndex = 1,
        [Description("Project reporting month index (1..12)")] int monthIndex = 1
    )
    {
        var text = observation.RawText.ToLowerInvariant();
        var action = observation.ImmediateAction.ToLowerInvariant();

        string kpiField;
        IndicatorCategory category;
        string clause;
        RiskSeverity severity;

        // Deterministic classification based on ISO 45001 / APEX-SOP-001 criteria
        if (text.Contains("fatal") || text.Contains("death") || text.Contains("killed"))
        {
            kpiField = "fatalities";
            category = IndicatorCategory.Lagging;
            clause = "APEX-SOP-001 Section 4.4.7";
            severity = RiskSeverity.Critical;
        }
        else if (text.Contains("lost time") || text.Contains("lti") || text.Contains("fracture") ||
                 text.Contains("hospitalized") || text.Contains("days off") || text.Contains("unable to work"))
        {
            kpiField = "lost_time_incidents";
            category = IndicatorCategory.Lagging;
            clause = "APEX-SOP-001 Section 4.4.4";
            severity = RiskSeverity.High;
        }
        else if (text.Contains("restricted") || text.Contains("light duty") || text.Contains("modified duty") || text.Contains("rwc"))
        {
            kpiField = "restricted_work";
            category = IndicatorCategory.Lagging;
            clause = "APEX-SOP-001 Section 4.4.3";
            severity = RiskSeverity.Medium;
        }
        else if (text.Contains("medical treatment") || text.Contains("physician") || text.Contains("mti") ||
                 text.Contains("clinic doctor") || text.Contains("stitches"))
        {
            kpiField = "medical_treatment";
            category = IndicatorCategory.Lagging;
            clause = "APEX-SOP-001 Section 4.4.2";
            severity = RiskSeverity.Medium;
        }
        else if (text.Contains("first aid") || text.Contains("bandage") || text.Contains("minor cut") || text.Contains("minor scratch"))
        {
            kpiField = "first_aid";
            category = IndicatorCategory.Lagging;
            clause = "APEX-SOP-001 Section 4.4.1";
            severity = RiskSeverity.Low;
        }
        else if (text.Contains("near miss") || text.Contains("near-miss") || text.Contains("almost struck") || text.Contains("fell down near"))
        {
            kpiField = "near_misses";
            category = IndicatorCategory.Leading;
            clause = "APEX-SOP-001 Section 4.3.6";
            severity = RiskSeverity.Medium;
        }
        else if (text.Contains("audit") || text.Contains("inspection vendor"))
        {
            kpiField = "audits";
            category = IndicatorCategory.Leading;
            clause = "APEX-SOP-001 Section 4.3.1";
            severity = RiskSeverity.Low;
        }
        else if (text.Contains("safety walk") || text.Contains("walkthrough"))
        {
            kpiField = "safety_walks";
            category = IndicatorCategory.Leading;
            clause = "APEX-SOP-001 Section 4.3.7";
            severity = RiskSeverity.Low;
        }
        else if (text.Contains("training") || text.Contains("toolbox talk") || text.Contains("briefing"))
        {
            kpiField = "training_hours";
            category = IndicatorCategory.Leading;
            clause = "APEX-SOP-001 Section 4.3.2";
            severity = RiskSeverity.Low;
        }
        else if (text.Contains("jsa") || text.Contains("job safety analysis") || text.Contains("risk assessment"))
        {
            kpiField = "jsa_count";
            category = IndicatorCategory.Leading;
            clause = "APEX-SOP-001 Section 4.3.3";
            severity = RiskSeverity.Low;
        }
        else
        {
            // Default proactive hazard observation
            kpiField = "hazard_observations";
            category = IndicatorCategory.Leading;
            clause = "APEX-SOP-001 Section 4.3.5";
            severity = RiskSeverity.Low;
        }

        // Determine Hierarchy of Controls
        HierarchyOfControls? hierarchy = null;
        if (action.Contains("eliminate") || action.Contains("remove hazard") || action.Contains("dispose"))
        {
            hierarchy = HierarchyOfControls.Elimination;
        }
        else if (action.Contains("substitute") || action.Contains("replace with safe"))
        {
            hierarchy = HierarchyOfControls.Substitution;
        }
        else if (action.Contains("guard") || action.Contains("barrier") || action.Contains("ventilation") ||
                 action.Contains("repaired scaffold") || action.Contains("plank") || action.Contains("toe-board") ||
                 text.Contains("scaffold") || text.Contains("guardrail"))
        {
            hierarchy = HierarchyOfControls.EngineeringControls;
        }
        else if (action.Contains("ppe") || action.Contains("harness") || action.Contains("goggles") ||
                 action.Contains("helmet") || action.Contains("gloves") || action.Contains("respirator"))
        {
            hierarchy = HierarchyOfControls.PersonalProtectiveEquipment;
        }
        else
        {
            hierarchy = HierarchyOfControls.AdministrativeControls;
        }

        var eventId = $"EVT-{Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()}";

        return new ValidatedSafetyEvent(
            EventId: eventId,
            ObservationId: observation.ObservationId,
            ProjectName: observation.ProjectName,
            SubcontractorName: observation.SubcontractorName,
            SubcontractorTab: targetTab,
            YearIndex: yearIndex,
            MonthIndex: monthIndex,
            Category: category,
            KpiField: kpiField,
            RiskSeverity: severity,
            SopClauseCitation: clause,
            HierarchyLevel: hierarchy,
            IsoStandardReference: "ISO 45001:2018",
            AuditNotes: $"Verified against {clause} and ISO 45001:2018."
        );
    }

    private static string FindDefaultIndexPath()
    {
        var dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            var candidate = Path.Combine(dir, "data", "synthetic_extracted", "synthetic_sop_index.json");
            if (File.Exists(candidate)) return candidate;
            var parent = Directory.GetParent(dir);
            if (parent == null) break;
            dir = parent.FullName;
        }
        return Path.Combine(Directory.GetCurrentDirectory(), "data", "synthetic_extracted", "synthetic_sop_index.json");
    }
}
