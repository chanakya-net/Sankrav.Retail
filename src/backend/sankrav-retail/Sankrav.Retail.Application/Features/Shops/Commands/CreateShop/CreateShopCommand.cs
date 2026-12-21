using Sankrav.Retail.Application.Common.Security;

using Sankrav.Retail.Application.Features.Shops.Commands.DeclareShopTaxProfile;

namespace Sankrav.Retail.Application.Features.Shops.Commands.CreateShop;

public sealed record CreateShopCommand(
    Guid UserId,
    Guid SessionId,
    string Name,
    string Address,
    string City,
    string State,
    string Pincode,
    string? ContactPerson,
    string? MobileNumber,
    string? GstNumber,
    ShopTaxProfileInput? TaxProfile = null)
{
    public SessionClaims? Session { get; init; }
    public bool FirstShop { get; init; }
    public Guid? GstLookupId { get; init; }
}
