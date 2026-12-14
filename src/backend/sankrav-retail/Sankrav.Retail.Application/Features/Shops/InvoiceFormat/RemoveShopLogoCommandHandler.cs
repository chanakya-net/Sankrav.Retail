using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Storage;
using Sankrav.Retail.Application.Features.Shops.Setup;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Shops.InvoiceFormat;

public sealed class RemoveShopLogoCommandHandler(
    ShopSetupAccess access,
    IShopInvoiceFormatSettingsRepository repository,
    ITenantFileStore fileStore,
    TimeProvider timeProvider)
{
#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.BasicShopSetup)]
    public async Task<ErrorOr<ShopInvoiceFormatSettingsDto>> HandleAsync(
        RemoveShopLogoCommand command,
        CancellationToken ct)
    {
        string? previousStorageKey = null;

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
                return ShopInvoiceFormatSettingsDto.From(command.ShopId, settings);
            },
            ct);

        if (!result.IsError && previousStorageKey is { Length: > 0 } keyToDelete)
        {
            await TryDeleteBestEffortAsync(command.ShopId, keyToDelete);
        }

        return result;
    }
#pragma warning restore CA1062

    private async Task TryDeleteBestEffortAsync(Guid shopId, string storageKey)
    {
        try
        {
            await fileStore.DeleteAsync(shopId, storageKey, CancellationToken.None);
        }
        catch (IOException)
        {
            // Best-effort cleanup of removed logo file.
        }
        catch (InvalidOperationException)
        {
            // Best-effort cleanup of removed logo file.
        }
    }
}
