using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Exports.Tally;

public sealed class TallyExportAccess(IShopRepository shops)
{
    public async Task<Error?> ReadDenialAsync(Guid actor, Guid shopId, CancellationToken ct)
    {
        var role = await shops.GetActiveRoleAsync(actor, shopId, ct);
        return role switch
        {
            ShopRole.Owner or ShopRole.Manager => null,
            null => Errors.Shop.MembershipNotFound,
            _ => Errors.Export.UserIsNotOwnerOrManager,
        };
    }
}
