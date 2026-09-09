// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using EnterpriseHse.Core.Models;

namespace EnterpriseHse.Core.Interfaces;

/// <summary>
/// Abstraction seam for multi-agent HSE coordinators orchestrating Intake, Regulatory Audit, and Spreadsheet Automation.
/// </summary>
public interface IHseAgentCoordinator
{
    string EngineName { get; }

    Task<AuditReceipt> ProcessObservationAsync(
        string rawText,
        string? projectName = null,
        string? subcontractorName = null,
        string? deckZone = null,
        string? immediateAction = null,
        int yearIndex = 1,
        int monthIndex = 1,
        CancellationToken cancellationToken = default
    );
}
