using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Storage;
using Sankrav.Retail.Application.Features.Shops.Setup;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Shops.InvoiceFormat;

public sealed class UploadShopLogoCommandHandler(
    ShopSetupAccess access,
    IShopRepository shops,
    IShopInvoiceFormatSettingsRepository repository,
    ITenantFileStore fileStore,
    TimeProvider timeProvider)
{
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

        // Write blob outside the database transaction; clean up on commit failure.
        var newStorageKey = TenantFileKeys.ShopLogo(command.ShopId, Guid.NewGuid());
        await using (var contentStream = new MemoryStream(command.Content, writable: false))
        {
            await fileStore.WriteAsync(command.ShopId, newStorageKey, contentStream, validatedContentType.Value, ct);
        }

        string? previousStorageKey = null;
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

        return result;
    }
#pragma warning restore CA1062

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

        return new PersistedLogo(ShopInvoiceFormatSettingsDto.From(command.ShopId, settings), previousKey);
    }

    private sealed record PersistedLogo(ShopInvoiceFormatSettingsDto Dto, string? PreviousStorageKey);

    private async Task TryDeleteBestEffortAsync(Guid shopId, string storageKey)
    {
        try
        {
            await fileStore.DeleteAsync(shopId, storageKey, CancellationToken.None);
        }
        catch (IOException)
        {
            // Best-effort cleanup of orphaned/superseded logo file.
        }
        catch (InvalidOperationException)
        {
            // Best-effort cleanup of orphaned/superseded logo file.
        }
    }
}
