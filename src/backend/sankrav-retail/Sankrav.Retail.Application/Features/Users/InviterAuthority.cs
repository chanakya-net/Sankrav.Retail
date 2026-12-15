using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Users;

/// <summary>
/// An invitation stays usable only while the inviter is still an active owner of the shop with the
/// authority version recorded when the invitation was sent. Callers load or lock the inviter's
/// membership themselves.
/// </summary>
internal static class InviterAuthority
{
    public static bool IsCurrent(ShopMembership? inviter, ShopInvitation invitation) =>
        inviter is not null
        && inviter.IsActive
        && inviter.Role == ShopRole.Owner
        && inviter.AuthorityVersion == invitation.InviterAuthorityVersion;
}
