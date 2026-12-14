using ErrorOr;
using Microsoft.Extensions.Logging;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Storage;
using Sankrav.Retail.Application.Features.Shops.Setup;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Shops.InvoiceFormat;

public sealed partial class RemoveShopLogoCommandHandler(
    ShopSetupAccess access,
    IShopInvoiceFormatSettingsRepository repository,
    ITenantFileStore fileStore,
    TimeProvider timeProvider,
    ILogger<RemoveShopLogoCommandHandler> logger)
{
    private static readonly TimeSpan OrphanGracePeriod = TimeSpan.FromMinutes(15);

#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.BasicShopSetup)]
    public async Task<ErrorOr<ShopInvoiceFormatSettingsDto>> HandleAsync(
        RemoveShopLogoCommand command,
        CancellationToken ct)
    {
        string? previousStorageKey = null;
        DateTimeOffset committedAt = default;

        var result = await access.WriteAsync<ShopInvoiceFormatSettingsDto>(
            command.Session,
            command.ActorUserId,
            command.ShopId,
            LicenceAction.BasicShopSetup,
            async (_, lease, token) =>
            {
                var saved = await repository.GetAsync(command.ShopId, token);
                if (ShopSetupAccess.Denial(lease.CurrentDecision(), allowSetup: true, allowRecovery: true) is { } denial)
                {
                    return denial;
                }

                var settings = saved ?? ShopInvoiceFormatSettings.Create(command.ShopId);
                if (command.ExpectedVersion is { } expected && expected != settings.Version)
                {
                    return Errors.InvoiceFormatSettings.VersionConflict;
                }

                var now = timeProvider.GetUtcNow();
                now = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));

                previousStorageKey = settings.ClearLogo(command.ActorUserId, now);
                committedAt = now;
                return ShopInvoiceFormatSettingsDto.From(command.ShopId, settings);
            },
            ct);

        if (!result.IsError)
        {
            if (previousStorageKey is { Length: > 0 } keyToDelete)
            {
                await TryDeleteBestEffortAsync(command.ShopId, keyToDelete);
            }

            await SweepStaleOrphansBestEffortAsync(command.ShopId, committedAt);
        }

        return result;
    }
#pragma warning restore CA1062

    private async Task SweepStaleOrphansBestEffortAsync(Guid shopId, DateTimeOffset referenceNow)
    {
        IReadOnlyList<TenantFileListEntry> existing;
        try
        {
            existing = await fileStore.ListCategoryAsync(
                shopId,
                TenantFileKeys.ShopLogoCategory,
                CancellationToken.None);
        }
#pragma warning disable CA1031 // Preserve committed logo removal across all storage provider errors.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogCleanupFailure(logger, ex.GetType().Name);
            return;
        }

        var cutoff = referenceNow - OrphanGracePeriod;
        foreach (var entry in existing)
        {
            if (entry.LastModifiedUtc > cutoff)
            {
                continue;
            }

            await TryDeleteBestEffortAsync(shopId, entry.Key);
        }
    }

    private async Task TryDeleteBestEffortAsync(Guid shopId, string storageKey)
    {
        try
        {
            await fileStore.DeleteAsync(shopId, storageKey, CancellationToken.None);
        }
#pragma warning disable CA1031 // Preserve committed logo removal across all storage provider errors.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogCleanupFailure(logger, ex.GetType().Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Best-effort shop logo storage cleanup failed ({Cause}).")]
    private static partial void LogCleanupFailure(ILogger logger, string cause);
}
