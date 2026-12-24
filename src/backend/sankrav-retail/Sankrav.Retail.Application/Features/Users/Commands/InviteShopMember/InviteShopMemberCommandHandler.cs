using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.Users.DTOs;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Users.Commands.InviteShopMember;

public sealed class InviteShopMemberCommandHandler(
    IMembershipAuthorityRepository authority,
    IShopRepository shopRepository,
    InvitationLifetime lifetime,
    ITenantWriteScope tenantScope,
    TimeProvider clock,
    ILiveSessionAuthority sessions)
{
    /// <summary>
    /// A coarse per-shop ceiling, so a compromised owner session cannot use the shop as a mail
    /// relay. Per-destination budgets belong to plan 08's abuse controls.
    /// </summary>
    private const int InvitationsPerShopPerHour = 20;

#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.OperationalCapacity)]
    public async Task<ErrorOr<ShopInvitationDto>> HandleAsync(
        InviteShopMemberCommand command,
        CancellationToken cancellationToken)
    {
        if (!MembershipAuthority.TryParseAssignableRole(command.Role, out var role))
        {
            return Errors.Users.RoleNotSupported;
        }

        var email = command.Email.Trim().ToLowerInvariant();
        var now = clock.GetUtcNow();

        await using var transaction = await authority.BeginAsync(cancellationToken);

        var existingUser = await authority.FindUserByEmailAsync(email, cancellationToken);
        await authority.LockUsersAsync(
            existingUser is null ? [command.ActorUserId] : [command.ActorUserId, existingUser.Id],
            cancellationToken);
        if (!await authority.LockShopAsync(command.ShopId, cancellationToken))
        {
            return Errors.Shop.ShopNotFound;
        }

        var actorMembership = await authority.LockMembershipAsync(command.ShopId, command.ActorUserId, cancellationToken);
        if (ValidateActorOwnership(actorMembership) is { } actorError)
        {
            return actorError;
        }

        if (await sessions.OwnerProofDenialAsync(command.Session, command.ActorUserId, cancellationToken) is { } unproved)
        {
            return unproved;
        }

        // Enter the target shop's transaction-local RLS scope before emitting shop audit rows.
        await tenantScope.EnterAsync(command.ShopId, cancellationToken);

        var shop = await shopRepository.GetByIdWithMembersAsync(command.ShopId, cancellationToken);
        if (await ValidateInvitationEligibilityAsync(shop, command.ShopId, email, now, cancellationToken) is { } eligibilityError)
        {
            return eligibilityError;
        }

        // A resend supersedes: at most one link for this shop and address is ever redeemable.
        await authority.RevokePendingInvitationsAsync(
            command.ShopId,
            email,
            now,
            cancellationToken,
            command.ActorUserId,
            actorMembership!.Role,
            "Superseded");

        var invitation = ShopInvitation.Create(
            command.ShopId,
            email,
            role,
            command.ActorUserId,
            actorMembership.AuthorityVersion,
            now.AddDays(lifetime.Days),
            now,
            actorMembership.Role);
        authority.AddInvitation(invitation);

        if (!await authority.CommitAsync(cancellationToken))
        {
            return Errors.Users.InvitationAlreadyMember;
        }

        return ToDto(invitation, now);
    }
#pragma warning restore CA1062

    private static Error? ValidateActorOwnership(ShopMembership? actorMembership)
    {
        if (actorMembership is null || !actorMembership.IsActive)
        {
            return Errors.Shop.MembershipNotFound;
        }

        return actorMembership.Role == ShopRole.Owner ? null : Errors.Shop.UserIsNotOwner;
    }

    private async Task<Error?> ValidateInvitationEligibilityAsync(
        Shop? shop,
        Guid shopId,
        string email,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (shop is null)
        {
            return Errors.Shop.ShopNotFound;
        }

        // An address with live access needs no invitation. A suspended or removed membership does:
        // accepting a fresh invitation is how it is reinstated.
        var invited = shop.Memberships.FirstOrDefault(sm =>
            sm.User is not null && string.Equals(sm.User.Email, email, StringComparison.OrdinalIgnoreCase));
        if (invited is { IsActive: true })
        {
            return Errors.Users.InvitationAlreadyMember;
        }

        if (await authority.CountRecentInvitationsAsync(shopId, now.AddHours(-1), cancellationToken)
            >= InvitationsPerShopPerHour)
        {
            return Errors.Users.InvitationBudgetExhausted;
        }

        return null;
    }

    private static ShopInvitationDto ToDto(ShopInvitation invitation, DateTimeOffset now) =>
        new(
            invitation.Id,
            invitation.ShopId,
            invitation.MaskedEmail,
            invitation.DeliveryState,
            MembershipAuthority.ToRoleLabel(invitation.Role),
            invitation.DescribeStatus(now),
            invitation.ExpiresAt,
            invitation.CreatedAt);
}

public sealed record InvitationLifetime(int Days);
