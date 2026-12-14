using ErrorOr;
using Microsoft.Extensions.Logging;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Storage;
using Sankrav.Retail.Application.Features.Shops.Setup;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Shops.InvoiceFormat;

public sealed partial class UploadShopLogoCommandHandler(
    ShopSetupAccess access,
    IShopRepository shops,
    IShopInvoiceFormatSettingsRepository repository,
    ITenantFileStore fileStore,
    IShopLogoDimensionValidator logoDimensionValidator,
    TimeProvider timeProvider,
    ILogger<UploadShopLogoCommandHandler> logger)
{
    private static readonly TimeSpan OrphanGracePeriod = TimeSpan.FromMinutes(15);

#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.BasicShopSetup)]
    public async Task<ErrorOr<ShopInvoiceFormatSettingsDto>> HandleAsync(
        UploadShopLogoCommand command,
        CancellationToken ct)
    {
        var validatedContentType = ShopLogoValidator.Validate(command.Content, command.DeclaredContentType);
        if (validatedContentType.IsError)
        {
            return validatedContentType.Errors;
        }

        if (await PreCheckOwnerAccessAsync(command, ct) is { } accessError)
        {
            return accessError;
        }

        var dimensions = logoDimensionValidator.ValidateDimensions(command.Content);
        if (dimensions.IsError)
        {
            return dimensions.Errors;
        }

        // Write validated bytes unchanged outside the database transaction; clean up on commit failure.
        var newStorageKey = TenantFileKeys.ShopLogo(command.ShopId, Guid.NewGuid());
        await WriteLogoBlobAsync(command.ShopId, newStorageKey, command.Content, validatedContentType.Value, ct);

        string? previousStorageKey = null;
        DateTimeOffset committedAt = default;
        ErrorOr<ShopInvoiceFormatSettingsDto> result;
        try
        {
            result = await access.WriteAsync<ShopInvoiceFormatSettingsDto>(
                command.Session,
                command.ActorUserId,
                command.ShopId,
                LicenceAction.BasicShopSetup,
                async (_, lease, token) =>
                {
                    var persist = await PersistLogoAsync(
                        command,
                        lease,
                        newStorageKey,
                        validatedContentType.Value,
                        token);
                    if (persist.IsError)
                    {
                        return persist.Errors;
                    }

                    previousStorageKey = persist.Value.PreviousStorageKey;
                    committedAt = persist.Value.CommittedAt;
                    return persist.Value.Dto;
                },
                ct);
        }
        catch
        {
            await TryDeleteBestEffortAsync(command.ShopId, newStorageKey);
            throw;
        }

        if (result.IsError)
        {
            await TryDeleteBestEffortAsync(command.ShopId, newStorageKey);
            return result.Errors;
        }

        if (previousStorageKey is { Length: > 0 } keyToDelete
            && !string.Equals(keyToDelete, newStorageKey, StringComparison.Ordinal))
        {
            await TryDeleteBestEffortAsync(command.ShopId, keyToDelete);
        }

        await SweepStaleOrphansBestEffortAsync(command.ShopId, newStorageKey, committedAt);
        return result;
    }
#pragma warning restore CA1062

    private async Task WriteLogoBlobAsync(
        Guid shopId,
        string storageKey,
        byte[] content,
        string contentType,
        CancellationToken ct)
    {
        await using var contentStream = new MemoryStream(content, writable: false);
        await fileStore.WriteAsync(shopId, storageKey, contentStream, contentType, ct);
    }

    private async Task<Error?> PreCheckOwnerAccessAsync(UploadShopLogoCommand command, CancellationToken ct)
    {
        if (!await access.IsLiveAsync(command.Session, command.ActorUserId, ct))
        {
            return Errors.Auth.SessionInvalidated;
        }

        var role = await shops.GetActiveRoleAsync(command.ActorUserId, command.ShopId, ct);
        if (role is null)
        {
            return Errors.Shop.MembershipNotFound;
        }

        return role == ShopRole.Owner ? null : Errors.Shop.UserIsNotOwner;
    }

    private async Task<ErrorOr<PersistedLogo>> PersistLogoAsync(
        UploadShopLogoCommand command,
        ShopLicenceLease lease,
        string newStorageKey,
        string contentType,
        CancellationToken ct)
    {
        var saved = await repository.GetAsync(command.ShopId, ct);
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

        var previousKey = settings.SetLogo(newStorageKey, contentType, command.ActorUserId, now);
        if (saved is null)
        {
            repository.Add(settings);
        }

        return new PersistedLogo(ShopInvoiceFormatSettingsDto.From(command.ShopId, settings), previousKey, now);
    }

    private sealed record PersistedLogo(
        ShopInvoiceFormatSettingsDto Dto,
        string? PreviousStorageKey,
        DateTimeOffset CommittedAt);

    private async Task SweepStaleOrphansBestEffortAsync(
        Guid shopId,
        string activeStorageKey,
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
#pragma warning disable CA1031 // Preserve committed logo upload across all storage provider errors.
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

            await TryDeleteBestEffortAsync(shopId, entry.Key);
        }
    }

    private async Task TryDeleteBestEffortAsync(Guid shopId, string storageKey)
    {
        try
        {
            await fileStore.DeleteAsync(shopId, storageKey, CancellationToken.None);
        }
#pragma warning disable CA1031 // Preserve committed logo upload or primary error across all storage provider errors.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogCleanupFailure(logger, ex.GetType().Name);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Best-effort shop logo storage cleanup failed ({Cause}).")]
    private static partial void LogCleanupFailure(ILogger logger, string cause);
}
