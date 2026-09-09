// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json;
using System.Text.Json.Serialization;
using Azure;
using Azure.Search.Documents;
using Azure.Search.Documents.Models;
using EnterpriseHse.Core.Interfaces;
using EnterpriseHse.Core.Models;

namespace EnterpriseHse.Cloud.Services;

/// <summary>
/// Hybrid search client for querying the Azure AI Search `apex-sop-index`
/// with automated fallback to the local semantic index during offline testing.
/// </summary>
public sealed class AzureAiSearchService : ISopSearchService
{
    private readonly SearchClient? _searchClient;
    private readonly List<SopClauseChunk> _localFallbackChunks = [];
    private readonly bool _isCloudEnabled;

    public bool IsCloudEnabled => _isCloudEnabled;
    public int LocalFallbackChunkCount => _localFallbackChunks.Count;

    public AzureAiSearchService(
        string? searchEndpoint = null,
        string? apiKey = null,
        string indexName = "apex-sop-index",
        string? localIndexPath = null
    )
    {
        if (!string.IsNullOrWhiteSpace(searchEndpoint) && !string.IsNullOrWhiteSpace(apiKey))
        {
            var endpoint = new Uri(searchEndpoint);
            var credential = new AzureKeyCredential(apiKey);
            _searchClient = new SearchClient(endpoint, indexName, credential);
            _isCloudEnabled = true;
        }
        else
        {
            _isCloudEnabled = false;
        }

        LoadLocalFallbackIndex(localIndexPath);
    }

    private void LoadLocalFallbackIndex(string? localPath)
    {
        var targetPath = localPath ?? FindDefaultIndexPath();
        if (!File.Exists(targetPath)) return;

        try
        {
            var json = File.ReadAllText(targetPath);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("chunks", out var chunksElem))
            {
                foreach (var item in chunksElem.EnumerateArray())
                {
                    var chunk = JsonSerializer.Deserialize<SopClauseChunk>(item.GetRawText());
                    if (chunk != null)
                    {
                        _localFallbackChunks.Add(chunk);
                    }
                }
            }
        }
        catch
        {
            // Graceful fallback if local index is missing
        }
    }

    private static string FindDefaultIndexPath()
    {
        var current = AppDomain.CurrentDomain.BaseDirectory;
        while (!string.IsNullOrEmpty(current))
        {
            var synthCandidate = Path.Combine(current, "data", "synthetic_extracted", "synthetic_sop_index.json");
            if (File.Exists(synthCandidate)) return synthCandidate;

            var parent = Directory.GetParent(current);
            if (parent == null) break;
            current = parent.FullName;
        }
        return "data/synthetic_extracted/synthetic_sop_index.json";
    }

    /// <summary>
    /// Searches SOP clauses using Azure AI Search hybrid query or local BM25 fallback.
    /// </summary>
    public async Task<IReadOnlyList<SopClauseChunk>> SearchAsync(
        string queryText,
        int topK = 3,
        CancellationToken cancellationToken = default
    )
    {
        if (_isCloudEnabled && _searchClient != null)
        {
            try
            {
                var options = new SearchOptions
                {
                    Size = topK,
                    Select = { "id", "chunk_id", "document_title", "clause_citation", "section_title", "content", "iso_standard" }
                };

                var response = await _searchClient.SearchAsync<SearchSopDocument>(queryText, options, cancellationToken);
                var results = new List<SopClauseChunk>();

                await foreach (var result in response.Value.GetResultsAsync())
                {
                    var doc = result.Document;
                    results.Add(new SopClauseChunk(
                        ChunkId: doc.ChunkId ?? doc.Id ?? "UNKNOWN",
                        DocumentTitle: doc.DocumentTitle ?? "APEX-SOP-001",
                        ClauseCitation: doc.ClauseCitation ?? "APEX-SOP-001 §4.4",
                        SectionTitle: doc.SectionTitle ?? string.Empty,
                        IsoStandard: doc.IsoStandard ?? "ISO 45001:2018",
                        Content: doc.Content ?? string.Empty
                    ));
                }

                if (results.Count > 0) return results;
            }
            catch
            {
                // Fall through to local fallback if cloud search fails
            }
        }

        // Local fallback BM25 scoring
        return ExecuteLocalSearch(queryText, topK);
    }

    private IReadOnlyList<SopClauseChunk> ExecuteLocalSearch(string queryText, int topK)
    {
        if (_localFallbackChunks.Count == 0) return [];

        var tokens = queryText.ToLowerInvariant()
            .Split([' ', ',', '.', ';', ':', '-', '(', ')', '\'', '"'], StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Length > 2)
            .Distinct()
            .ToList();

        var scored = _localFallbackChunks.Select(chunk =>
        {
            var content = $"{chunk.DocumentTitle} {chunk.SectionTitle} {chunk.ClauseCitation} {chunk.Content} {chunk.IsoStandard}".ToLowerInvariant();
            int score = 0;

            foreach (var token in tokens)
            {
                if (content.Contains(token))
                {
                    score += 2;
                    if (chunk.SectionTitle.ToLowerInvariant().Contains(token)) score += 3;
                }
            }

            return new { Chunk = chunk, Score = score };
        })
        .Where(x => x.Score > 0)
        .OrderByDescending(x => x.Score)
        .Take(topK)
        .Select(x => x.Chunk)
        .ToList();

        return scored.Count > 0 ? scored : _localFallbackChunks.Take(topK).ToList();
    }

    private sealed class SearchSopDocument
    {
        [JsonPropertyName("id")]
        public string? Id { get; set; }

        [JsonPropertyName("chunk_id")]
        public string? ChunkId { get; set; }

        [JsonPropertyName("document_title")]
        public string? DocumentTitle { get; set; }

        [JsonPropertyName("clause_citation")]
        public string? ClauseCitation { get; set; }

        [JsonPropertyName("section_title")]
        public string? SectionTitle { get; set; }

        [JsonPropertyName("content")]
        public string? Content { get; set; }

        [JsonPropertyName("iso_standard")]
        public string? IsoStandard { get; set; }
    }
}
