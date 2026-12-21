using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Infrastructure.Account;

internal sealed class AccountAccess(
    ApplicationDbContext db,
    SessionEvidence evidence,
    AccountState state,
    ProtectionGate protection,
    TimeProvider clock) : IAccountAccess
{
    private readonly List<(string Subject, string Sid)> _terminations = [];

    public async Task<bool> VerifyRefreshAsync(string hash, CancellationToken ct)
    {
        var row = await evidence.Valid(clock.GetUtcNow()).Where(e =>
            db.RefreshTokens.Any(r => r.AuthSessionId == e.Session.Id && r.TokenHash == hash))
            .SingleOrDefaultAsync(ct);
        return row != null && await evidence.CheckAsync(row, ct);
    }

    public Task<bool> ValidLockedAsync(Guid sessionId, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        return evidence.Valid(now).AnyAsync(e => e.Session.Id == sessionId && e.Session.StatusVerifiedAt > now.AddMinutes(-5), ct);
    }

    public async Task<ErrorOr<Success>> ProtectAsync(Guid sessionId, CancellationToken ct)
    {
        var row = await evidence.Valid(clock.GetUtcNow()).SingleOrDefaultAsync(e => e.Session.Id == sessionId, ct);
        if (row is null)
        {
            return Errors.Auth.SessionInvalidated;
        }

        if (!row.Session.StrongProof)
        {
            return Errors.Account.SecondFactorNeeded;
        }

        if (!await protection.ReadyAsync(ct) || !await protection.EnsureAsync(row.Link, ct))
        {
            return Errors.Account.AccessUnavailable;
        }

        return Result.Success;
    }

    public async Task<bool> LockGrantAsync(Guid sessionId, CancellationToken ct)
    {
        var subject = await (from session in db.AuthSessions
                             join link in db.Set<AccountLink>() on session.AccountLinkId equals link.Id
                             where session.Id == sessionId && link.Issuer == state.Issuer
                             select link.Subject).SingleOrDefaultAsync(ct);
        if (subject == null || await state.LockAsync(subject, ct) is not { Uncertain: false, Quarantined: false })
        {
            return false;
        }

        var now = clock.GetUtcNow();
        var row = await evidence.Valid(now).SingleOrDefaultAsync(e => e.Session.Id == sessionId && e.Session.StrongProof, ct);
        return row != null && (row.Link.ProtectionAcknowledgedAt.HasValue || await protection.MarkAsync(row.Link.Id, now, ct));
    }

    public Task<bool> SharesCentralSessionAsync(AuthSession prior, Guid replacement, CancellationToken ct) =>
        evidence.Valid(clock.GetUtcNow()).AnyAsync(e => e.Session.Id == replacement && e.Session.Id != prior.Id
            && e.Session.UserId == prior.UserId && e.Session.AccountLinkId == prior.AccountLinkId
            && e.Session.CreatedAt >= prior.CreatedAt && e.Session.ProviderSid == prior.ProviderSid, ct);

    public async Task QueueEndAsync(Guid userId, Guid? sessionId, DateTimeOffset now, CancellationToken ct)
    {
        var rows = await (from session in db.AuthSessions.AsNoTracking()
                          join link in db.Set<AccountLink>() on session.AccountLinkId equals link.Id
                          where session.UserId == userId && link.Issuer == state.Issuer && session.RevokedAt == null
                              && (sessionId == null || session.Id == sessionId)
                          select new { Link = link, session.ProviderSid }).ToListAsync(ct);
        foreach (var row in rows)
        {
            // Local sign-out is not echoed by Account. Close siblings sharing this central
            // session, leaving the target (or the entire revoke-all batch) to the session repository.
            if (sessionId.HasValue)
            {
                await state.RevokeAsync(row.Link, row.ProviderSid, null, now, ct, exceptSession: sessionId);
            }

            if (await state.SignOutAsync(row.Link, row.ProviderSid, now, ct))
            {
                _terminations.Add((row.Link.Subject, row.ProviderSid));
            }
        }
    }

    public async Task DeliverAsync(CancellationToken ct)
    {
        foreach (var (subject, sid) in _terminations.Take(1))
        {
            await state.DeliverAfterCommitAsync(subject, sid, ct);
        }

        _terminations.Clear();
    }
}
