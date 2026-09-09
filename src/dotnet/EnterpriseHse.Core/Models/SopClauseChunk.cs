// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json.Serialization;

namespace EnterpriseHse.Core.Models;

/// <summary>
/// Individual semantic chunk from compiled corporate SOPs and ISO standards.
/// </summary>
public sealed record SopClauseChunk(
    [property: JsonPropertyName("chunk_id")] string ChunkId,
    [property: JsonPropertyName("document_title")] string DocumentTitle,
    [property: JsonPropertyName("clause_citation")] string ClauseCitation,
    [property: JsonPropertyName("section_title")] string SectionTitle,
    [property: JsonPropertyName("iso_standard")] string IsoStandard,
    [property: JsonPropertyName("content")] string Content
);
