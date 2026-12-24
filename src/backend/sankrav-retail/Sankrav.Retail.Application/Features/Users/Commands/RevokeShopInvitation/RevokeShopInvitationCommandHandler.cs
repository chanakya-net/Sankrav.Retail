using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Users.Commands.RevokeShopInvitation;

public sealed class RevokeShopInvitationCommandHandler(
    IMembershipAuthorityRepository authority,
    ITenantWriteScope tenantScope,
    TimeProvider clock,
    ILiveSessionAuthority sessions)
{
#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.MemberRemoval)]
    public async Task<ErrorOr<bool>> HandleAsync(
        RevokeShopInvitationCommand command,
        CancellationToken cancellationToken)
    {
        await using var transaction = await authority.BeginAsync(cancellationToken);

        await authority.LockUsersAsync([command.ActorUserId], cancellationToken);
        if (!await authority.LockShopAsync(command.ShopId, cancellationToken))
        {
            return Errors.Shop.ShopNotFound;
        }

        var actorMembership = await authority.LockMembershipAsync(command.ShopId, command.ActorUserId, cancellationToken);
        if (actorMembership is null || !actorMembership.IsActive)
        {
            return Errors.Shop.MembershipNotFound;
        }

        if (actorMembership.Role != ShopRole.Owner)
        {
            return Errors.Shop.UserIsNotOwner;
        }

        if (await sessions.OwnerProofDenialAsync(command.Session, command.ActorUserId, cancellationToken) is { } unproved)
        {
            return unproved;
        }

        // Enter the target shop's transaction-local RLS scope before emitting shop audit rows.
        await tenantScope.EnterAsync(command.ShopId, cancellationToken);

        var invitation = await authority.LockInvitationAsync(command.InvitationId, cancellationToken);
        if (invitation is null || invitation.ShopId != command.ShopId)
        {
            return Errors.Users.InvitationNotFound;
        }

        var now = clock.GetUtcNow();
        if (!invitation.IsPending(now))
        {
            return Errors.Users.InvitationNotAcceptable;
        }

        invitation.Revoke(now, command.ActorUserId, actorMembership.Role, "Revoked");

        return await authority.CommitAsync(cancellationToken)
            ? true
            : Errors.Users.InvitationNotAcceptable;
    }
#pragma warning restore CA1062
}
