using ErrorOr;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Features.Shops.Setup;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Shops.InvoiceFormat;

public sealed class GetShopInvoiceFormatQueryHandler(
    ShopSetupAccess access,
    IShopInvoiceFormatSettingsRepository repository)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public Task<ErrorOr<ShopInvoiceFormatSettingsDto>> HandleAsync(
        GetShopInvoiceFormatQuery query,
        CancellationToken ct) =>
        access.ReadAsync<ShopInvoiceFormatSettings?, ShopInvoiceFormatSettingsDto>(
            query.Session,
            query.ActorUserId,
            query.ShopId,
            async (_, token) =>
            {
                var saved = await repository.GetAsync(query.ShopId, token);
                return ErrorOrFactory.From(saved);
            },
            (saved, _) => ShopInvoiceFormatSettingsDto.From(query.ShopId, saved),
            ct);
#pragma warning restore CA1062
}
