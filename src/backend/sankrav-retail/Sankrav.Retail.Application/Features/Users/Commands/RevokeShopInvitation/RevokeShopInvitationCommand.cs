using Sankrav.Retail.Application.Common.Security;

namespace Sankrav.Retail.Application.Features.Users.Commands.RevokeShopInvitation;

public sealed record RevokeShopInvitationCommand(Guid ActorUserId, Guid ShopId, Guid InvitationId)
{
    /// <summary>The calling device session, whose two-step proof backs the owner's authority.</summary>
    public SessionClaims? Session { get; init; }
}
