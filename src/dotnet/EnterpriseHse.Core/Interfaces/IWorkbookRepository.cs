// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using EnterpriseHse.Core.Models;

namespace EnterpriseHse.Core.Interfaces;

/// <summary>
/// Abstraction seam for workbook storage repositories managing templates, reports, and receipts.
/// </summary>
public interface IWorkbookRepository
{
    bool IsCloudEnabled { get; }

    Task<string> SaveReportAsync(
        string localFilePath,
        string blobFileName,
        CancellationToken cancellationToken = default
    );

    Task<string> SaveReportBytesAsync(
        byte[] contentBytes,
        string blobFileName,
        string? localOutputDir = null,
        CancellationToken cancellationToken = default
    );

    Task<string> SaveReceiptAsync(
        AuditReceipt receipt,
        string receiptFileName,
        string? localOutputDir = null,
        CancellationToken cancellationToken = default
    );

    Task<Stream> GetTemplateStreamAsync(
        string templateBlobName,
        string fallbackLocalPath,
        CancellationToken cancellationToken = default
    );
}
