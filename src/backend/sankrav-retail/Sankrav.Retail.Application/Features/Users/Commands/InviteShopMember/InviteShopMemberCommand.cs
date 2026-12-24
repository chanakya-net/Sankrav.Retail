using Sankrav.Retail.Application.Common.Security;

namespace Sankrav.Retail.Application.Features.Users.Commands.InviteShopMember;

/// <summary>
/// Offers a shop-scoped role to one email address. Re-issuing for the same address supersedes the
/// earlier offer, so a resend never leaves two redeemable links.
/// </summary>
public sealed record InviteShopMemberCommand(
    Guid ActorUserId,
    Guid ShopId,
    string Email,
    string Role)
{
    /// <summary>The calling device session, whose two-step proof backs the owner's authority.</summary>
    public SessionClaims? Session { get; init; }
}
