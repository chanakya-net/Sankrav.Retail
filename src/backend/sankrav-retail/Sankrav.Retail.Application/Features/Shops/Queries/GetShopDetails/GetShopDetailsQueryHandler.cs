using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Features.Shops.DTOs;
using Sankrav.Retail.Application.Features.Shops.Setup;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Shops.Queries.GetShopDetails;

public sealed class GetShopDetailsQueryHandler(
    ShopSetupAccess access,
    IShopRepository shops,
    IBankAccountRepository banks,
    IShopInvoiceFormatSettingsRepository invoiceFormats)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public Task<ErrorOr<ShopDetailsDto>> HandleAsync(GetShopDetailsQuery query, CancellationToken ct) =>
        access.ReadAsync<Facts, ShopDetailsDto>(query.Session, query.UserId, query.ShopId, async (role, token) =>
        {
            var shop = await shops.GetByIdAsync(query.ShopId, token);
            if (shop is null)
            {
                return Errors.Shop.ShopNotFound;
            }

            // Staff do not see bank accounts, so their details leave these fields empty.
            var accounts = role is ShopRole.Owner or ShopRole.Manager
                ? await banks.FindAsync(x => x.ShopId == query.ShopId, token)
                : [];
            var invoiceFormat = await invoiceFormats.GetAsync(query.ShopId, token);
            return new Facts(shop, accounts.Count > 0 ? accounts[0] : null, invoiceFormat);
        }, (facts, hint) => ShopDetailsDto.From(facts.Shop, facts.Account, hint, facts.InvoiceFormat), ct);
#pragma warning restore CA1062

    private sealed record Facts(Shop Shop, BankAccount? Account, ShopInvoiceFormatSettings? InvoiceFormat);
}
