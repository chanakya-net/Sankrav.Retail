using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Storage;
using Sankrav.Retail.Application.Features.Shops.Setup;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Shops.InvoiceFormat;

public sealed class GetShopLogoQueryHandler(
    ShopSetupAccess access,
    IShopInvoiceFormatSettingsRepository repository,
    ITenantFileStore fileStore)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<ShopLogoFileResult>> HandleAsync(
        GetShopLogoQuery query,
        CancellationToken ct)
    {
        var metadata = await access.ReadAsync<LogoPointer, LogoPointer>(
            query.Session,
            query.ActorUserId,
            query.ShopId,
            async (_, token) =>
            {
                var saved = await repository.GetAsync(query.ShopId, token);
                if (saved is null || string.IsNullOrEmpty(saved.LogoStorageKey) || string.IsNullOrEmpty(saved.LogoContentType))
                {
                    return Errors.InvoiceFormatSettings.LogoNotFound;
                }

                return new LogoPointer(saved.LogoStorageKey, saved.LogoContentType);
            },
            (pointer, _) => pointer,
            ct);

        if (metadata.IsError)
        {
            return metadata.Errors;
        }

        var file = await fileStore.OpenReadAsync(query.ShopId, metadata.Value.StorageKey, ct);
        if (file is null)
        {
            return Errors.InvoiceFormatSettings.LogoNotFound;
        }

        return new ShopLogoFileResult(file, metadata.Value.ContentType);
    }
#pragma warning restore CA1062

    private sealed record LogoPointer(string StorageKey, string ContentType);
}
