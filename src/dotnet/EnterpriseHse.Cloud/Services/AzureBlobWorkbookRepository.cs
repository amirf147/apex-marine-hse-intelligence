// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

using System.Text.Json;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using EnterpriseHse.Core.Interfaces;
using EnterpriseHse.Core.Models;

namespace EnterpriseHse.Cloud.Services;

/// <summary>
/// Cloud repository managing Excel workbook templates, generated monthly KPI reports,
/// and SHA-256 cryptographic audit receipts via Azure Blob Storage or local fallback.
/// </summary>
public sealed class AzureBlobWorkbookRepository : IWorkbookRepository
{
    private readonly BlobServiceClient? _blobServiceClient;
    private readonly string _rawContainerName;
    private readonly string _generatedContainerName;
    private readonly string _receiptsContainerName;
    private readonly bool _isCloudEnabled;

    public bool IsCloudEnabled => _isCloudEnabled;

    public AzureBlobWorkbookRepository(
        string? connectionString = null,
        string rawContainer = "raw-protocols",
        string generatedContainer = "generated-workbooks",
        string receiptsContainer = "audit-receipts"
    )
    {
        _rawContainerName = rawContainer;
        _generatedContainerName = generatedContainer;
        _receiptsContainerName = receiptsContainer;

        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            _blobServiceClient = new BlobServiceClient(connectionString);
            _isCloudEnabled = true;
        }
        else
        {
            _isCloudEnabled = false;
        }
    }

    /// <summary>
    /// Persists a generated Excel report to Azure Blob Storage and local filesystem.
    /// </summary>
    public async Task<string> SaveReportAsync(
        string localFilePath,
        string blobFileName,
        CancellationToken cancellationToken = default
    )
    {
        if (_isCloudEnabled && _blobServiceClient != null && File.Exists(localFilePath))
        {
            var containerClient = _blobServiceClient.GetBlobContainerClient(_generatedContainerName);
            await containerClient.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);

            var blobClient = containerClient.GetBlobClient(blobFileName);
            await using var fileStream = File.OpenRead(localFilePath);
            await blobClient.UploadAsync(fileStream, overwrite: true, cancellationToken);
            return blobClient.Uri.ToString();
        }

        return localFilePath;
    }

    /// <summary>
    /// Persists a generated Excel report byte array to Azure Blob Storage and local filesystem.
    /// </summary>
    public async Task<string> SaveReportBytesAsync(
        byte[] contentBytes,
        string blobFileName,
        string? localOutputDir = null,
        CancellationToken cancellationToken = default
    )
    {
        if (_isCloudEnabled && _blobServiceClient != null)
        {
            var containerClient = _blobServiceClient.GetBlobContainerClient(_generatedContainerName);
            await containerClient.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);

            var blobClient = containerClient.GetBlobClient(blobFileName);
            using var stream = new MemoryStream(contentBytes);
            await blobClient.UploadAsync(stream, overwrite: true, cancellationToken);
            return blobClient.Uri.ToString();
        }

        // Local fallback save
        var outputDir = localOutputDir ?? Path.Combine(Directory.GetCurrentDirectory(), "output");
        try
        {
            Directory.CreateDirectory(outputDir);
            var localPath = Path.Combine(outputDir, blobFileName);
            await File.WriteAllBytesAsync(localPath, contentBytes, cancellationToken);
            return localPath;
        }
        catch
        {
            var tempPath = Path.Combine(Path.GetTempPath(), blobFileName);
            await File.WriteAllBytesAsync(tempPath, contentBytes, cancellationToken);
            return tempPath;
        }
    }

    /// <summary>
    /// Persists a cryptographic audit receipt to Azure Blob Storage and local filesystem.
    /// </summary>
    public async Task<string> SaveReceiptAsync(
        AuditReceipt receipt,
        string receiptFileName,
        string? localOutputDir = null,
        CancellationToken cancellationToken = default
    )
    {
        var json = JsonSerializer.Serialize(receipt, new JsonSerializerOptions { WriteIndented = true });

        if (_isCloudEnabled && _blobServiceClient != null)
        {
            var containerClient = _blobServiceClient.GetBlobContainerClient(_receiptsContainerName);
            await containerClient.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: cancellationToken);

            var blobClient = containerClient.GetBlobClient(receiptFileName);
            using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
            await blobClient.UploadAsync(stream, overwrite: true, cancellationToken);
            return blobClient.Uri.ToString();
        }

        // Local fallback save
        var outputDir = localOutputDir ?? Path.Combine(Directory.GetCurrentDirectory(), "output");
        try
        {
            Directory.CreateDirectory(outputDir);
            var localPath = Path.Combine(outputDir, receiptFileName);
            await File.WriteAllTextAsync(localPath, json, cancellationToken);
            return localPath;
        }
        catch
        {
            var tempPath = Path.Combine(Path.GetTempPath(), receiptFileName);
            await File.WriteAllTextAsync(tempPath, json, cancellationToken);
            return tempPath;
        }
    }

    /// <summary>
    /// Retrieves a stream to the template Excel workbook, streaming from Azure Blob Storage if available,
    /// or falling back to local filesystem storage.
    /// </summary>
    public async Task<Stream> GetTemplateStreamAsync(
        string templateBlobName,
        string fallbackLocalPath,
        CancellationToken cancellationToken = default
    )
    {
        if (_isCloudEnabled && _blobServiceClient != null)
        {
            var containerClient = _blobServiceClient.GetBlobContainerClient(_rawContainerName);
            var blobClient = containerClient.GetBlobClient(templateBlobName);
            if (await blobClient.ExistsAsync(cancellationToken))
            {
                var response = await blobClient.DownloadStreamingAsync(cancellationToken: cancellationToken);
                return response.Value.Content;
            }
        }

        if (File.Exists(fallbackLocalPath))
        {
            return File.OpenRead(fallbackLocalPath);
        }

        throw new FileNotFoundException($"Template not found in blob '{templateBlobName}' or local path '{fallbackLocalPath}'.");
    }
}
