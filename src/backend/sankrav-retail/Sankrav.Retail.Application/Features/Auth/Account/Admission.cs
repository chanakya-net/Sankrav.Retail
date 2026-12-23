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
        if (target.Invite is { } invitation)
        {
            return await JoinAsync(proof, invitation, ct);
        }

        var id = proof.Account;
        if (!AdmissionProof.HasVerifiedEmail(id))
        {
            return new("email-needed");
        }

        await using var transaction = await authority.BeginAsync(ct);
        var stream = await store.LockAsync(id.Sub, ct);
        if (stream.Quarantined)
        {
            return Outcome.Unavailable;
        }

        var link = await store.FindAsync(id.Sub, ct);
        if (RejectsProof(link, proof, target.Joined))
        {
            return Outcome.Denied;
        }

        await authority.LockUsersAsync(link == null ? [] : [link.UserId], ct);
        var now = clock.GetUtcNow();
        if (!proof.Current(now) || !await store.BindAsync(id, ct))
        {
            return Outcome.Restart;
        }

        var email = id.Email!.Trim().ToLowerInvariant();
        if (await RecordCollisionIfNeededAsync(email, link, id.Sub, now, ct))
        {
            await unit.CommitTransactionAsync(ct);
            return Outcome.Denied;
        }

        var person = await FindOrCreateAsync(proof, link, email, now, ct);
        if (person is null)
        {
            return Outcome.Denied;
        }

        if (link != null && !ProjectContact(person.User, link, proof, email))
        {
            return Outcome.Restart;
        }

        var selected = AuthShopSelection.Resolve(person.User, target.Joined?.ShopId);
        if (target.Joined is { } joined && selected.ActiveShopId != joined.ShopId)
        {
            return Outcome.Denied;
        }

        if (selected.ActiveShopRole == nameof(ShopRole.Owner) && !proof.Strong)
        {
            return Outcome.SecondFactor;
        }

        // Link the verified person, but never issue a temporary password-only session for first-shop setup.
        var guide = target.GuideFirstShop && selected.Shops.Count == 0 && !proof.Strong;
        var session = guide ? null : await IssueSessionAsync(person, proof, target, selected.ActiveShopId, ct);
        await unit.SaveChangesAsync(ct);
        if (link is null)
        {
            await store.QueueLinkAsync(person.Link.Id, ct);
        }

        await unit.CommitTransactionAsync(ct);
        return session is null
            ? Outcome.SecondFactor with { UserId = person.User.Id }
            : new Outcome("signed-in", session, target.Page) { UserId = person.User.Id, ShopId = session.ActiveShopId };
    }

    private async Task<Outcome> JoinAsync(AdmissionProof proof, InvitationEvidence invitation, CancellationToken ct)
    {
        if (!proof.Strong)
        {
            return Outcome.SecondFactor;
        }

        var offer = await authority.PeekInvitationAsync(invitation.Invitation.Offer.InvitationId, ct);
        if (offer is null || !Matches(offer, invitation, proof, clock.GetUtcNow()))
        {
            return Outcome.Denied;
        }

        if (!await store.ProtectJoinAsync(invitation, ct))
        {
            return Outcome.Unavailable;
        }

        var id = proof.Account;
        await using var transaction = await authority.BeginAsync(ct);
        var stream = await store.LockAsync(id.Sub, ct);
        if (stream.Quarantined || stream.Uncertain)
        {
            return Outcome.Unavailable;
        }

        var link = await store.FindAsync(id.Sub, ct);
        if (RejectsProof(link, proof))
        {
            return Outcome.Denied;
        }

        await tenant.EnterAsync(offer.ShopId, ct);
        var licence = await fence.EnterAsync(offer.ShopId, LicenceAction.OperationalCapacity, ct);
        if (licence.IsError || licence.Value.SuspensionDenial() != null)
        {
            return Outcome.Denied;
        }

        await authority.LockUsersAsync(link == null ? [offer.InvitedByUserId] : [offer.InvitedByUserId, link.UserId], ct);
        var now = clock.GetUtcNow();
        if (!proof.Current(now) || !await store.BindAsync(id, ct))
        {
            return Outcome.Restart;
        }

        // Identity resolves a handoff only for the verified owner of the invited address.
        if (await RecordCollisionIfNeededAsync(offer.Email, link, id.Sub, now, ct))
        {
            await unit.CommitTransactionAsync(ct);
            return Outcome.Denied;
        }

        // The invited address can be a secondary login. Only ordinary sign-in may update a linked profile.
        var person = await FindOrCreateAsync(proof, link, offer.Email, now, ct);
        if (person is null || !await LockAndJoinAsync(person.User, offer, invitation, proof, licence.Value, ct))
        {
            return Outcome.Denied;
        }

        person.Link.ProtectionAcknowledgedAt ??= now;
        person.Link.LinkAcknowledgedAt ??= now;
        await unit.SaveChangesAsync(ct);
        await store.RecordJoinAsync(offer.Id, person.Link.Id, now, ct);
        await unit.CommitTransactionAsync(ct);
        return new Outcome("joined") { UserId = person.User.Id, ShopId = offer.ShopId };
    }

    private static bool RejectsProof(AccountLink? link, AdmissionProof proof, JoinedShop? expected = null) =>
        link?.Retired == true || link?.ContactVersion > proof.Status.ContactVersion
        || (expected != null && link?.UserId != expected.UserId);

    private async Task<bool> RecordCollisionIfNeededAsync(
        string email,
        AccountLink? link,
        string subject,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var existing = await authority.FindUserByEmailAsync(email, ct);
        if (existing is null || existing.Id == link?.UserId)
        {
            return false;
        }

        await store.RecordCollisionAsync(subject, now, ct);
        return true;
    }

    private sealed record Person(User User, AccountLink Link);

    private async Task<Person?> FindOrCreateAsync(
        AdmissionProof proof,
        AccountLink? link,
        string email,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var id = proof.Account;
        if (link != null)
        {
            var user = await users.GetByIdWithDetailsAsync(link.UserId, ct);
            if (user is null || !user.IsLoginEnabled || user.CentrallyBlocked || user.MinimumRevision > id.SecurityRevision)
            {
                return null;
            }

            return new Person(user, link);
        }

        var created = User.FromAccount(email, proof.NameOr(email));
        link = new AccountLink
        {
            Id = Guid.NewGuid(),
            Issuer = id.Iss,
            Subject = id.Sub,
            UserId = created.Id,
            LinkedAt = now,
            ContactVersion = proof.Status.ContactVersion,
            ProjectedAt = id.Iat,
        };
        authority.AddUser(created);
        store.Add(link);
        return new Person(created, link);
    }

    private Task<AuthResult> IssueSessionAsync(
        Person person,
        AdmissionProof proof,
        Destination target,
        Guid? shopId,
        CancellationToken ct)
    {
        var binding = new AccountSessionProof(
            person.Link.Id,
            proof.Account.Sid,
            proof.Account.SecurityRevision,
            proof.Status.Expires,
            proof.Status.Verified,
            proof.Strong,
            target.Channel,
            target.Installation);
        return sessions.IssueForProvedAccountAsync(person.User, new(person.User.Id, binding), shopId, ct);
    }

    private static bool ProjectContact(User user, AccountLink link, AdmissionProof proof, string email)
    {
        if (proof.Account.Iat >= link.ProjectedAt)
        {
            user.ProjectAccount(email, proof.NameOr(email));
            link.ProjectedAt = proof.Account.Iat;
        }
        else if (!user.IsEmailVerified || user.Email != email)
        {
            return false;
        }

        link.ContactVersion = proof.Status.ContactVersion;
        return true;
    }

    private async Task<bool> LockAndJoinAsync(
        User user,
        ShopInvitation offer,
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
        if (row == null || row.ShopId != shop || row.Email != offer.Email || row.InvitedByUserId != offer.InvitedByUserId)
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

    private static bool Matches(ShopInvitation row, InvitationEvidence evidence, AdmissionProof proof, DateTimeOffset now)
    {
        var id = proof.Account;
        var offer = evidence.Invitation.Offer;
        return evidence.Issuer == id.Iss && evidence.Subject == id.Sub && evidence.Sid == id.Sid
            && evidence.SecurityRevision == id.SecurityRevision && evidence.ContactVersion == proof.Status.ContactVersion
            && evidence.Expires > now && offer.Workspace == row.ShopId.ToString("D")
            && row.Id == offer.InvitationId && row.Version == offer.Version && row.ChallengeId == evidence.Invitation.ChallengeId
            && row.RevokedAt == null && row.ExpiresAt > now;
    }
}
