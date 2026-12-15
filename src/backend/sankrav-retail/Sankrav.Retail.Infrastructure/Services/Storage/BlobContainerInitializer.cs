using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace Sankrav.Retail.Infrastructure.Services.Storage;

/// <summary>
/// Creates a private blob container once per instance when configured to, so concurrent first writes
/// share one create call.
/// </summary>
internal sealed class BlobContainerInitializer(BlobContainerClient containerClient, bool createIfNotExists) : IDisposable
{
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private volatile bool _initialized;

    public async Task EnsureCreatedAsync(CancellationToken cancellationToken)
    {
        if (!createIfNotExists || _initialized)
        {
            return;
        }

        await _initLock.WaitAsync(cancellationToken);
        try
        {
            if (_initialized)
            {
                return;
            }

            await containerClient.CreateIfNotExistsAsync(
                PublicAccessType.None,
                cancellationToken: cancellationToken);
            _initialized = true;
        }
        finally
        {
            _initLock.Release();
        }
    }

    public void Dispose() => _initLock.Dispose();
}
