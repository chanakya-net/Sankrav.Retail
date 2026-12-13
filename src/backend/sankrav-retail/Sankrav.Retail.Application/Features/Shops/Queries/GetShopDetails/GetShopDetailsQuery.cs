using Sankrav.Retail.Application.Common.Security;

namespace Sankrav.Retail.Application.Features.Shops.Queries.GetShopDetails;

public sealed record GetShopDetailsQuery(Guid UserId, Guid ShopId)
{
    public SessionClaims? Session { get; init; }
}
