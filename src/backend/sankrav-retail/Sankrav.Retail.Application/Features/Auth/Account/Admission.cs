using Sankrav.Identity.Contracts;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Features.Auth.DTOs;
using Sankrav.Retail.Application.Features.Users;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Domain.ValueObjects;

namespace Sankrav.Retail.Application.Features.Auth.Account;

public interface IAccountAdmissionStore
{
    Task<AccountCursor> LockAsync(string subject, CancellationToken ct);
    Task<AccountLink?> FindAsync(string subject, CancellationToken ct);
    Task<bool> BindAsync(IdentityResult account, CancellationToken ct);
    void Add(AccountLink link);
    Task QueueLinkAsync(Guid id, CancellationToken ct);
    Task RecordCollisionAsync(string subject, DateTimeOffset now, CancellationToken ct);
    Task<bool> ProtectJoinAsync(InvitationEvidence evidence, CancellationToken ct);
    Task RecordJoinAsync(Guid invitation, Guid link, DateTimeOffset now, CancellationToken ct);
}

public sealed class Admission(
    IAccountAdmissionStore store,
    IMembershipAuthorityRepository authority,
    IUserRepository users,
    IAuthSessionService sessions,
    IUnitOfWork unit,
    IShopLicenceFence fence,
    ITenantWriteScope tenant,
    TimeProvider clock)
{
    public async Task<Outcome> AdmitAsync(AdmissionProof proof, Destination target, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(proof);
        ArgumentNullException.ThrowIfNull(target);
        var id = proof.Account;
        if (id.EmailVerified != true || string.IsNullOrWhiteSpace(id.Email))
        {
            return new("email-needed");
        }

        ShopInvitation? offer = null;
        if (target.Invite is { } invitation)
        {
            offer = await authority.PeekInvitationAsync(invitation.Invitation.Offer.InvitationId, ct);
            if (!Matches(offer, invitation, proof, clock.GetUtcNow()))
            {
                return Outcome.Denied;
            }

            if (offer!.Role == ShopRole.Owner && !proof.Strong)
            {
                return Outcome.SecondFactor;
            }

            if (!await store.ProtectJoinAsync(invitation, ct))
            {
                return Outcome.Unavailable;
            }
        }

        await using var transaction = await authority.BeginAsync(ct);
        var stream = await store.LockAsync(id.Sub, ct);
        if (stream.Quarantined || (offer != null && stream.Uncertain))
        {
            return Outcome.Unavailable;
        }

        var link = await store.FindAsync(id.Sub, ct);
        if (link?.Retired == true || link?.ContactVersion > proof.Status.ContactVersion)
        {
            return Outcome.Denied;
        }

        ShopLicenceLease? lease = null;
        var actors = new List<Guid>();
        if (offer != null)
        {
            await tenant.EnterAsync(offer.ShopId, ct);
            var licence = await fence.EnterAsync(offer.ShopId, LicenceAction.OperationalCapacity, ct);
            if (licence.IsError || licence.Value.SuspensionDenial() != null)
            {
                return Outcome.Denied;
            }

            lease = licence.Value;
            actors.Add(offer.InvitedByUserId);
        }

        if (link != null)
        {
            actors.Add(link.UserId);
        }

        await authority.LockUsersAsync(actors, ct);
        var now = clock.GetUtcNow();
        if (!proof.Current(now) || !await store.BindAsync(id, ct))
        {
            return Outcome.Restart;
        }

        return await AdmitLockedAsync(proof, target, link, lease, now, ct);
    }

    private async Task<Outcome> AdmitLockedAsync(
        AdmissionProof proof,
        Destination target,
        AccountLink? link,
        ShopLicenceLease? lease,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var id = proof.Account;
        var email = id.Email!.Trim().ToLowerInvariant();
        var existing = await authority.FindUserByEmailAsync(email, ct);
        if (existing != null && existing.Id != link?.UserId)
        {
            await store.RecordCollisionAsync(id.Sub, now, ct);
            await unit.CommitTransactionAsync(ct);
            return Outcome.Denied;
        }

        var created = link == null;
        User? user;
        if (link == null)
        {
            user = User.FromAccount(email, proof.Name);
            link = new AccountLink { Id = Guid.NewGuid(), Issuer = id.Iss, Subject = id.Sub, UserId = user.Id, LinkedAt = now };
            authority.AddUser(user);
            store.Add(link);
        }
        else
        {
            user = await users.GetByIdWithDetailsAsync(link.UserId, ct);
            if (user is null || !user.IsLoginEnabled || user.CentrallyBlocked || user.MinimumRevision > id.SecurityRevision)
            {
                return Outcome.Denied;
            }

            if (!ProjectContact(user, link, proof, email))
            {
                return Outcome.Restart;
            }
        }

        link.ContactVersion = proof.Status.ContactVersion;
        link.ProjectedAt = Math.Max(link.ProjectedAt, id.Iat);
        if (target.Invite is { } invite && lease is { } grant)
        {
            if (!await LockAndJoinAsync(user, invite, proof, grant, ct))
            {
                return Outcome.Denied;
            }

            link.ProtectionAcknowledgedAt ??= now;
            link.LinkAcknowledgedAt ??= now;
        }

        var selected = AuthShopSelection.Resolve(user, lease?.ShopId);
        if (selected.ActiveShopRole == nameof(ShopRole.Owner) && !proof.Strong)
        {
            return Outcome.SecondFactor;
        }

        // Link the verified person, but never issue a temporary password-only session for first-shop setup.
        var guide = target.GuideFirstShop && selected.Shops.Count == 0 && !proof.Strong;
        var binding = new AccountSessionProof(link.Id, id.Sid, id.SecurityRevision, proof.Status.Expires, proof.Status.Verified,
            proof.Strong, target.Channel, target.Installation);
        var result = guide ? null : await sessions.IssueForProvedAccountAsync(user, new(user.Id, binding), selected.ActiveShopId, ct);
        await unit.SaveChangesAsync(ct);
        if (target.Invite is { } accepted)
        {
            await store.RecordJoinAsync(accepted.Invitation.Offer.InvitationId, link.Id, now, ct);
        }
        else if (created)
        {
            await store.QueueLinkAsync(link.Id, ct);
        }

        await unit.CommitTransactionAsync(ct);
        return result is null
            ? Outcome.SecondFactor with { UserId = user.Id }
            : new Outcome("signed-in", result, target.Page) { UserId = user.Id, ShopId = result.ActiveShopId };
    }

    private static bool ProjectContact(User user, AccountLink link, AdmissionProof proof, string email)
    {
        if (proof.Account.Iat < link.ProjectedAt)
        {
            return user.IsEmailVerified && user.Email == email;
        }

        user.ProjectAccount(email, proof.Name);
        return true;
    }

    private async Task<bool> LockAndJoinAsync(
        User user,
        InvitationEvidence evidence,
        AdmissionProof proof,
        ShopLicenceLease lease,
        CancellationToken ct)
    {
        var shop = lease.ShopId;
        if (!await authority.LockShopAsync(shop, ct) || await authority.FindShopAsync(shop, ct) is null)
        {
            return false;
        }

        var row = await authority.LockInvitationAsync(evidence.Invitation.Offer.InvitationId, ct);
        if (row == null || row.ShopId != shop
            || (row.Role == ShopRole.Owner && !proof.Strong))
        {
            return false;
        }

        var inviter = await authority.LockMembershipAsync(shop, row.InvitedByUserId, ct);
        var membership = await authority.LockMembershipAsync(shop, user.Id, ct);
        // Time spent waiting on the shop, offer and membership locks consumes the hand-off lifetime.
        var now = clock.GetUtcNow();
        if (!Matches(row, evidence, proof, now) || !proof.Current(now) || lease.SuspensionDenial() != null)
        {
            return false;
        }

        if (row.AcceptedAt != null)
        {
            return row.AcceptedByUserId == user.Id && membership is { IsActive: true };
        }

        if (!InviterAuthority.IsCurrent(inviter, row) || membership is { IsActive: true }
            || (MemberSeatPolicy.Applies(lease)
                && MemberSeatPolicy.AdmissionDenial(lease, await authority.CountActiveMembersAsync(shop, ct), false) != null))
        {
            return false;
        }

        var reinstate = membership != null;
        if (membership == null)
        {
            membership = ShopMembership.Create(shop, user.Id, row.Role, false);
            user.AddShopMembership(membership);
            await authority.AddMembershipAsync(membership, ct);
        }
        else
        {
            membership.Reinstate(row.Role);
        }

        row.Accept(user.Id, now, row.Role, membership.Id, reinstated: reinstate);
        return true;
    }

    private static bool Matches(ShopInvitation? row, InvitationEvidence evidence, AdmissionProof proof, DateTimeOffset now)
    {
        var id = proof.Account;
        var offer = evidence.Invitation.Offer;
        return evidence.Issuer == id.Iss && evidence.Subject == id.Sub && evidence.Sid == id.Sid
            && evidence.SecurityRevision == id.SecurityRevision && evidence.ContactVersion == proof.Status.ContactVersion
            && evidence.Expires > now && row is not null && offer.Workspace == row.ShopId.ToString("D")
            && row.Id == offer.InvitationId && row.Version == offer.Version && row.ChallengeId == evidence.Invitation.ChallengeId
            && string.Equals(row.Email, id.Email, StringComparison.OrdinalIgnoreCase) && row.RevokedAt == null && row.ExpiresAt > now;
    }
}
