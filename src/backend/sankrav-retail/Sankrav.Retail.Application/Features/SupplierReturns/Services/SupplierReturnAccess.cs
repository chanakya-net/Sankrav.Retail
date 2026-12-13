using ErrorOr;
using Sankrav.Retail.Application.Common.Operations;
using Sankrav.Retail.Application.Common.Posting;
using Sankrav.Retail.Application.Common.Time;
using Sankrav.Retail.Application.Features.SupplierReturns.DTOs;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Domain.ValueObjects;

namespace Sankrav.Retail.Application.Features.SupplierReturns.Services;

public sealed class SupplierReturnAccess(IUserRepository users, IShopRepository shops)
{
    public async Task<ErrorOr<Shop>> AuthorizeAsync(Guid actorId, Guid shopId, bool owner, CancellationToken ct)
    {
        var actor = await users.GetByIdWithDetailsAsync(actorId, ct);
        var membership = actor?.ShopMemberships.FirstOrDefault(x => x.ShopId == shopId && x.IsActive);
        if (membership is null || (owner ? membership.Role != ShopRole.Owner : membership.Role is not (ShopRole.Owner or ShopRole.Manager)))
        {
            return Error.Forbidden(
                "SupplierReturn.Forbidden",
                owner ? "Only an owner may accept credit or reverse a receipt." : "Only an owner or manager may manage supplier returns.");
        }

        var shop = await shops.GetByIdAsync(shopId, ct);
        return shop is null ? Error.NotFound("Shop.NotFound", "Shop was not found.") : shop;
    }
}
