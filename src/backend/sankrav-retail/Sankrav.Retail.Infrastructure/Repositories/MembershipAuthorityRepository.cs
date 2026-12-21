using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class MembershipAuthorityRepository(ApplicationDbContext db, IUnitOfWork unitOfWork)
    : IMembershipAuthorityRepository
{
    private const string LockSavepoint = "membership_authority_lock";
    private const long SharedIdentityLockKey = 7463218941;

    public async Task<IAsyncDisposable> BeginAsync(CancellationToken ct) =>
        await db.Database.BeginTransactionAsync(ct);

    public Task AcquireIdentityLockAsync(CancellationToken ct) =>
        db.AcquireAdvisoryXactLockAsync(SharedIdentityLockKey, ct);

    public async Task LockUsersAsync(IReadOnlyList<Guid> userIds, CancellationToken ct)
    {
        // Ascending id order, de-duplicated: the first leg of the authority-lock protocol.
        foreach (var userId in userIds.Distinct().OrderBy(id => id))
        {
            _ = await db.Set<Sankrav.Retail.Domain.Entities.User>().Where(row => row.Id == userId).ForUpdate().Select(row => row.Id)
                .ToListAsync(ct);
        }
    }

    public async Task<bool> LockShopAsync(Guid shopId, CancellationToken ct)
    {
        // Raw SQL reason: Preserve the admission root-lock statement observed by existing deterministic lock-wait probes.
        var locked = await db.Database
            .SqlQuery<Guid>($"SELECT id AS \"Value\" FROM shops WHERE id = {shopId} FOR UPDATE")
            .ToListAsync(ct);
        return locked.Count > 0;
    }

    public async Task<ShopMembership?> LockMembershipAsync(Guid shopId, Guid userId, CancellationToken ct)
    {
        _ = await db
            .Set<Sankrav.Retail.Domain.Entities.ShopMembership>()
            .Where(row => row.ShopId == shopId
            && row.UserId == userId)
            .ForUpdate()
            .Select(row => row.Id)
            .ToListAsync(ct);

        return await db.ShopMemberships
            .Include(sm => sm.User)
            .FirstOrDefaultAsync(sm => sm.ShopId == shopId && sm.UserId == userId, ct);
    }

    public Task<RowLockOutcome> TryLockUserAsync(
        Guid userId,
        bool forShare,
        CancellationToken ct) =>
        forShare ? WithinBudgetAsync(
            db.Users
        .Where(user => user.Id == userId)
        .ForShare()
        .Select(user => user.Id),
            ct) : WithinBudgetAsync(
            db.Users
        .Where(user => user.Id == userId)
        .ForUpdate()
        .Select(user => user.Id),
            ct);

    public Task<RowLockOutcome> TryLockShopAsync(
        Guid shopId,
        CancellationToken ct) =>
        TryLockShopAsync(shopId, forShare: false, ct);

    public Task<RowLockOutcome> TryLockShopAsync(
        Guid shopId,
        bool forShare,
        CancellationToken ct) =>
        forShare
            ? WithinBudgetAsync(
                db.Shops
                    .Where(shop => shop.Id == shopId)
                    .ForShare()
                    .Select(shop => shop.Id),
                ct)
            : WithinBudgetAsync(
                db.Shops
                    .Where(shop => shop.Id == shopId)
                    .ForUpdate()
                    .Select(shop => shop.Id),
                ct);

    public Task<RowLockOutcome> TryLockMembershipAsync(
        Guid shopId,
        Guid userId,
        CancellationToken ct) =>
        WithinBudgetAsync(
            db.ShopMemberships
        .Where(member => member.ShopId == shopId
            && member.UserId == userId)
        .ForUpdate()
        .Select(member => member.Id),
            ct);

    private async Task<RowLockOutcome> WithinBudgetAsync(IQueryable<Guid> lockQuery, CancellationToken ct)
    {
        var transaction = db.Database.CurrentTransaction ?? throw new InvalidOperationException(
            "Authority row locks require an open transaction.");
        var previous = await db.ReadLockTimeoutAsync(ct);
        await transaction.CreateSavepointAsync(LockSavepoint, ct);
        try
        {
            await db.SetLockTimeoutAsync(LockWait.Brief, ct);
            var rows = await lockQuery
                .ToListAsync(ct);
            await db.SetLocalConfigAsync("lock_timeout", previous, ct);
            await transaction.ReleaseSavepointAsync(LockSavepoint, ct);
            return rows.Count == 0 ? RowLockOutcome.NotFound : RowLockOutcome.Acquired;
        }
        catch (Exception error) when (error.GetBaseException() is PostgresException { SqlState: PostgresErrorCodes.LockNotAvailable })
        {
            // Rolling back to the savepoint also restores the caller's lock timeout.
            await transaction.RollbackToSavepointAsync(LockSavepoint, CancellationToken.None);
            await transaction.ReleaseSavepointAsync(LockSavepoint, CancellationToken.None);
            return RowLockOutcome.TimedOut;
        }
    }

    public Task<User?> FindUserAsync(Guid userId, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);

    public Task<ShopMembership?> FindMembershipAsync(Guid shopId, Guid userId, CancellationToken ct) =>
        db.ShopMemberships.AsNoTracking().FirstOrDefaultAsync(m => m.ShopId == shopId && m.UserId == userId, ct);

    public Task<User?> FindUserByEmailAsync(string normalizedEmail, CancellationToken ct) =>
        db.Users.FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

    public Task<Shop?> FindShopAsync(Guid shopId, CancellationToken ct) =>
        db.Shops.FirstOrDefaultAsync(s => s.Id == shopId, ct);

    public void AddUser(User user) => db.Users.Add(user);

    public Task<ShopInvitation?> PeekInvitationAsync(Guid invitationId, CancellationToken ct) =>
        db.Set<ShopInvitation>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == invitationId, ct);

    public async Task<ShopInvitation?> LockInvitationAsync(Guid invitationId, CancellationToken ct)
    {
        _ = await db.Set<ShopInvitation>().Where(row => row.Id == invitationId).ForUpdate().Select(row => row.Id)
            .ToListAsync(ct);

        return await db.Set<ShopInvitation>().FirstOrDefaultAsync(x => x.Id == invitationId, ct);
    }

    public async Task<IReadOnlyList<ShopInvitation>> GetInvitationsForShopAsync(Guid shopId, CancellationToken ct) =>
        await db.Set<ShopInvitation>()
            .AsNoTracking()
            .Where(x => x.ShopId == shopId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync(ct);

#pragma warning disable IB1004 // Preserve the existing call contract and argument order.
    public async Task RevokePendingInvitationsAsync(
        Guid shopId,
        string? email,
        DateTimeOffset now,
        CancellationToken ct,
        Guid? actorUserId = null,
        ShopRole? actorRole = null,
        string reason = "Revoked")
#pragma warning restore IB1004
    {
        var normalized = email?.Trim().ToLowerInvariant();

        var pending = await db.Set<ShopInvitation>()
            .Where(x => x.ShopId == shopId
                && x.AcceptedAt == null
                && x.RevokedAt == null
                && (normalized == null || x.Email == normalized))
            .ToListAsync(ct);

        foreach (var invitation in pending)
        {
            invitation.Revoke(now, actorUserId, actorRole, reason);
        }
    }

    public Task<int> CountRecentInvitationsAsync(Guid shopId, DateTimeOffset since, CancellationToken ct) =>
        db.Set<ShopInvitation>().CountAsync(x => x.ShopId == shopId && x.CreatedAt > since, ct);

    public Task<int> CountActiveMembersAsync(Guid shopId, CancellationToken ct) =>
        db.ShopMemberships.CountAsync(x => x.ShopId == shopId && x.Status == MembershipStatus.Active, ct);

    public void AddInvitation(ShopInvitation invitation) => db.Add(invitation);

    public async Task AddMembershipAsync(ShopMembership membership, CancellationToken ct) =>
        await db.ShopMemberships.AddAsync(membership, ct);

    public async Task<bool> CommitAsync(CancellationToken ct)
    {
        try
        {
            await unitOfWork.SaveChangesAsync(ct);
            await unitOfWork.CommitTransactionAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException ex) when (unitOfWork.IsConcurrencyConflict(ex))
        {
            await unitOfWork.RollbackTransactionAsync(ct);
            return false;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            await unitOfWork.RollbackTransactionAsync(ct);
            return false;
        }
    }
}
