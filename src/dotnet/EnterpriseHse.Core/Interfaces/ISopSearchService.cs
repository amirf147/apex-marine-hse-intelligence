// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using EnterpriseHse.Core.Models;

namespace EnterpriseHse.Core.Interfaces;

/// <summary>
/// Abstraction seam for hybrid semantic search over SOP regulatory clauses and ISO standards.
/// </summary>
public interface ISopSearchService
{
    bool IsCloudEnabled { get; }

    int LocalFallbackChunkCount { get; }

    Task<IReadOnlyList<SopClauseChunk>> SearchAsync(
        string queryText,
        int topK = 3,
        CancellationToken cancellationToken = default
    );
}
