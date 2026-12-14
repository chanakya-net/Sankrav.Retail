using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Sankrav.Retail.Application.Common.Storage;
using Sankrav.Retail.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace Sankrav.Retail.Infrastructure.Services.Storage;

internal sealed class AzureBlobTenantFileStore : ITenantFileStore, IDisposable
{
    private const string DefaultContentType = "application/octet-stream";

    private readonly BlobContainerClient _containerClient;
    private readonly bool _createContainerIfNotExists;
    private readonly SemaphoreSlim _containerInitLock = new(1, 1);
    private volatile bool _containerInitialized;

    public AzureBlobTenantFileStore(IOptions<FileStorageOptions> options)
        : this(CreateContainerClient(options.Value), options.Value.CreateContainerIfNotExists)
    {
    }

    internal AzureBlobTenantFileStore(
        BlobContainerClient containerClient,
        bool createContainerIfNotExists = false)
    {
        _containerClient = containerClient;
        _createContainerIfNotExists = createContainerIfNotExists;
    }

    public async Task<Stream> OpenWriteAsync(
        Guid shopId,
        string key,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        TenantFileKeys.Validate(shopId, key);
        await EnsureContainerAsync(cancellationToken);
        var blobClient = _containerClient.GetBlobClient(key);
        var options = new BlobOpenWriteOptions
        {
            HttpHeaders = new BlobHttpHeaders
            {
                ContentType = NormalizeContentType(contentType),
            },
        };

        return await blobClient.OpenWriteAsync(overwrite: true, options, cancellationToken);
    }

    public async Task WriteAsync(
        Guid shopId,
        string key,
        Stream content,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        TenantFileKeys.Validate(shopId, key);
        await EnsureContainerAsync(cancellationToken);
        var blobClient = _containerClient.GetBlobClient(key);
        var options = new BlobUploadOptions
        {
            HttpHeaders = new BlobHttpHeaders
            {
                ContentType = NormalizeContentType(contentType),
            },
        };

        await blobClient.UploadAsync(content, options, cancellationToken);
    }

    public async Task<TenantFileReadResult?> OpenReadAsync(
        Guid shopId,
        string key,
        CancellationToken cancellationToken = default)
    {
        TenantFileKeys.Validate(shopId, key);
        await EnsureContainerAsync(cancellationToken);
        var blobClient = _containerClient.GetBlobClient(key);

        try
        {
            var response = await blobClient.DownloadStreamingAsync(cancellationToken: cancellationToken);
            var details = response.Value.Details;
            var contentType = NormalizeContentType(details.ContentType);
            return new TenantFileReadResult(response.Value.Content, contentType, details.ContentLength);
        }
        catch (RequestFailedException ex) when (ex.Status == 404)
        {
            return null;
        }
    }

    public async Task DeleteAsync(
        Guid shopId,
        string key,
        CancellationToken cancellationToken = default)
    {
        TenantFileKeys.Validate(shopId, key);
        await EnsureContainerAsync(cancellationToken);
        var blobClient = _containerClient.GetBlobClient(key);
        await blobClient.DeleteIfExistsAsync(
            DeleteSnapshotsOption.IncludeSnapshots,
            cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<TenantFileListEntry>> ListCategoryAsync(
        Guid shopId,
        string category,
        CancellationToken cancellationToken = default)
    {
        var prefix = TenantFileKeys.CategoryPrefix(shopId, category);
        await EnsureContainerAsync(cancellationToken);

        var entries = new List<TenantFileListEntry>();
        await foreach (var blob in _containerClient.GetBlobsAsync(
            traits: BlobTraits.None,
            states: BlobStates.None,
            prefix: prefix,
            cancellationToken: cancellationToken))
        {
            var lastModified = blob.Properties.LastModified ?? DateTimeOffset.UtcNow;
            entries.Add(new TenantFileListEntry(blob.Name, lastModified));
        }

        return entries;
    }

    public void Dispose() => _containerInitLock.Dispose();

    private async Task EnsureContainerAsync(CancellationToken cancellationToken)
    {
        if (!_createContainerIfNotExists || _containerInitialized)
        {
            return;
        }

        await _containerInitLock.WaitAsync(cancellationToken);
        try
        {
            if (_containerInitialized)
            {
                return;
            }

            await _containerClient.CreateIfNotExistsAsync(
                PublicAccessType.None,
                cancellationToken: cancellationToken);
            _containerInitialized = true;
        }
        finally
        {
            _containerInitLock.Release();
        }
    }

    private static BlobContainerClient CreateContainerClient(FileStorageOptions options)
    {
        if (!string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            var emulatorClient = new BlobServiceClient(options.ConnectionString);
            return emulatorClient.GetBlobContainerClient(options.ContainerName);
        }

        if (string.IsNullOrWhiteSpace(options.BlobServiceUri))
        {
            throw new InvalidOperationException("FileStorage:BlobServiceUri must be configured for AzureBlob.");
        }

        var credential = AzureCredentials.Create(options.ManagedIdentityClientId);
        var serviceClient = new BlobServiceClient(new Uri(options.BlobServiceUri), credential);
        return serviceClient.GetBlobContainerClient(options.ContainerName);
    }

    private static string NormalizeContentType(string? contentType) =>
        string.IsNullOrWhiteSpace(contentType) ? DefaultContentType : contentType.Trim();
}
