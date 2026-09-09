// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.ComponentModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using EnterpriseHse.Core.Models;
using Microsoft.SemanticKernel;

namespace EnterpriseHse.SemanticKernel.Plugins;

/// <summary>
/// Semantic Kernel Plugin for normalizing and extracting structured field observations.
/// </summary>
public sealed class FieldIntakePlugin
{
    [KernelFunction, Description("Normalizes raw supervisor notes or voice memos into a structured RawFieldObservation.")]
    public RawFieldObservation ParseFieldNote(
        [Description("Raw natural language field text or observation")] string rawText,
        [Description("Optional project name")] string? projectName = null,
        [Description("Optional subcontractor corporate name")] string? subcontractorName = null,
        [Description("Optional deck location")] string? deckZone = null,
        [Description("Optional immediate corrective action taken")] string? immediateAction = null
    )
    {
        var resolvedProject = projectName ?? ExtractProject(rawText) ?? "Hull S-1048";
        var resolvedSub = subcontractorName ?? ExtractSubcontractor(rawText) ?? "Nordic Marine Electrical Oy";
        var resolvedDeck = deckZone ?? ExtractDeck(rawText) ?? "Deck 4";
        var resolvedAction = immediateAction ?? ExtractAction(rawText) ?? "Reported to site supervisor.";

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawText + DateTime.UtcNow.Ticks));
        var obsId = $"OBS-{Convert.ToHexString(hashBytes)[..8].ToUpperInvariant()}";

        return new RawFieldObservation(
            ObservationId: obsId,
            Timestamp: DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            ProjectName: resolvedProject,
            SubcontractorName: resolvedSub,
            RawText: rawText,
            DeckZone: resolvedDeck,
            ImmediateAction: resolvedAction,
            ReportedBy: "Field Supervisor"
        );
    }

    private static string? ExtractProject(string text)
    {
        var match = Regex.Match(text, @"(Project\s+[A-Za-z0-9\-]+|Hull\s+\d+|Seas\s+Sovereign[^\,\.]*)", RegexOptions.IgnoreCase);
        return match.Success ? match.Value.Trim() : null;
    }

    private static string? ExtractSubcontractor(string text)
    {
        var match = Regex.Match(text, @"(Nordic\s+Marine[^\,\.]*|Baltic\s+Insulation[^\,\.]*|Subcontractor\s+[A-Za-z0-9]+)", RegexOptions.IgnoreCase);
        return match.Success ? match.Value.Trim() : null;
    }

    private static string? ExtractDeck(string text)
    {
        var match = Regex.Match(text, @"(Deck\s+\d+[^\,\.]*|Cabin\s+\d+|Galley|Engine\s+Room)", RegexOptions.IgnoreCase);
        return match.Success ? match.Value.Trim() : null;
    }

    private static string? ExtractAction(string text)
    {
        var match = Regex.Match(text, @"(Action:\s*[^;\.\n]+|Immediate action:\s*[^;\.\n]+|corrected on site|stopped work)", RegexOptions.IgnoreCase);
        return match.Success ? match.Value.Trim() : null;
    }
}
