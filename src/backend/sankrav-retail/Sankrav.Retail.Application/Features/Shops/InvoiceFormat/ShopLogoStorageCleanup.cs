using Microsoft.Extensions.Logging;
using Sankrav.Retail.Application.Common.Storage;

namespace Sankrav.Retail.Application.Features.Shops.InvoiceFormat;

/// <summary>
/// Best-effort removal of shop logo blobs that no settings row points at. Storage failures are logged
/// through the caller's logger and never undo the committed logo change or replace the primary error.
/// </summary>
internal static partial class ShopLogoStorageCleanup
{
    private static readonly TimeSpan OrphanGracePeriod = TimeSpan.FromMinutes(15);

    public static async Task SweepStaleOrphansBestEffortAsync(
        ITenantFileStore fileStore,
        ILogger logger,
        Guid shopId,
        string? activeStorageKey,
        DateTimeOffset referenceNow)
    {
        IReadOnlyList<TenantFileListEntry> existing;
        try
        {
            existing = await fileStore.ListCategoryAsync(
                shopId,
                TenantFileKeys.ShopLogoCategory,
                CancellationToken.None);
        }
#pragma warning disable CA1031 // Preserve the committed logo change across all storage provider errors.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogCleanupFailure(logger, ex.GetType().Name);
            return;
        }

        var cutoff = referenceNow - OrphanGracePeriod;
        foreach (var entry in existing)
        {
            if (string.Equals(entry.Key, activeStorageKey, StringComparison.Ordinal)
                || entry.LastModifiedUtc > cutoff)
            {
                continue;
            }

            await TryDeleteBestEffortAsync(fileStore, logger, shopId, entry.Key);
        }
    }

    public static async Task TryDeleteBestEffortAsync(
        ITenantFileStore fileStore,
        ILogger logger,
        Guid shopId,
        string storageKey)
    {
        try
        {
            await fileStore.DeleteAsync(shopId, storageKey, CancellationToken.None);
        }
#pragma warning disable CA1031 // Preserve the committed logo change or primary error across all storage provider errors.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogCleanupFailure(logger, ex.GetType().Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Best-effort shop logo storage cleanup failed ({Cause}).")]
    private static partial void LogCleanupFailure(ILogger logger, string cause);
}
