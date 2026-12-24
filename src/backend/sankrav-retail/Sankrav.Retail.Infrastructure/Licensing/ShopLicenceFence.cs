using Sankrav.Retail.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Web.Persistence;
using System.Data;
using ErrorOr;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Policies;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Retail.Infrastructure.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using Npgsql;
using LicenceErrors = Sankrav.Retail.Application.Common.Errors.Errors.Licence;

namespace Sankrav.Retail.Infrastructure.Licensing;

public sealed class ShopLicenceFence(
    ApplicationDbContext db,
    ILicenceActionPolicy policy,
    TimeProvider clock,
    IOptionsMonitor<LicensingEnforcementOptions>? enforcementOptions = null)
    : IShopLicenceFence
{
    private const string Savepoint = "shop_licence_fence";

    public Task<ErrorOr<ShopLicenceLease>> EnterAsync(Guid shopId, LicenceAction action, CancellationToken cancellationToken)
    {
        // The second binding read must see a projection that committed while we waited for the lock.
        if (Transaction.GetDbTransaction().IsolationLevel != IsolationLevel.ReadCommitted)
        {
            throw new InvalidOperationException("The shop licence fence requires a read-committed source transaction.");
        }

        return WithinSavepointAsync(() => LockAndReadAsync(shopId, action, cancellationToken), cancellationToken);
    }

    internal Task<ErrorOr<Success>> EnterProjectionAsync(Guid accountId, Guid shopId, CancellationToken ct) =>
        WithinBudgetAsync<Success>(async () =>
        {
            await LockAsync(accountId, shopId, shared: false, ct);
            return Result.Success;
        }, ct);

    internal Task<ErrorOr<Success>> EnterDualProjectionAsync(Guid accountId, Guid firstShopId, Guid secondShopId, CancellationToken ct) =>
        WithinBudgetAsync<Success>(async () =>
        {
            foreach (var shopId in new[] { firstShopId, secondShopId }.Distinct().Order())
            {
                await LockAsync(accountId, shopId, shared: false, ct);
            }

            return Result.Success;
        }, ct);

    internal Task<ErrorOr<Success>> EnterObservationAsync(Guid accountId, Guid[] shopIds, CancellationToken ct) =>
        WithinBudgetAsync<Success>(async () =>
        {
            foreach (var shopId in shopIds.Order())
            {
                await LockAsync(accountId, shopId, shared: true, ct);
            }

            return Result.Success;
        }, ct);

    private async Task<ErrorOr<Held<ShopLicenceLease>>> LockAndReadAsync(Guid shopId, LicenceAction action, CancellationToken ct)
    {
        if (await LockShopAsync(shopId, ct) is not { } entry)
        {
            return LicenceErrors.ScopeMismatch;
        }

        // A separate statement, so its snapshot sees a projection that committed while we waited for the lock.
        // Every writer of these rows holds the fence exclusively, so one snapshot reads them all.
        var accountId = entry.AccountId;
        var row = await (
            from state in db.Set<ShopLicenseState>().AsNoTracking()
            where state.ShopId == shopId
            join evidence in ShopLicenceFacts.Query(db, shopId) on state.ShopId equals evidence.ShopId
            join restriction in db.Set<AccountLicenseRestriction>() on state.AccountId equals restriction.AccountId into restrictions
            from restriction in restrictions.DefaultIfEmpty()
            select new { Shop = state, Account = restriction, Facts = evidence }).SingleOrDefaultAsync(ct);
        var shop = row?.Shop;
        if (shop?.AccountId != accountId)
        {
            return LicenceErrors.Busy;
        }

        var facts = row?.Facts;
        if (shop is not null && facts?.CutoffAt is { } cutoff)
        {
            ApplyExceptionCutoff(shop, cutoff);
        }

        var account = row?.Account;
        var proofs = facts is null ? null : new LicenseProofIssuance(facts.ShopIssuedAt, facts.AccountIssuedAt);
        // A sibling can advance the shared account head; the shop's own slot activation still gates its trading.
        var pending = await CoverageActivationEvidence.IsPendingAsync(db, shop, facts, ct);
        var now = clock.GetUtcNow();
        var enforcementEnabled = enforcementOptions?.CurrentValue.EnforcementEnabled == true;
        var lease = new ShopLicenceLease(shopId, accountId, account?.Revision, shop?.Revision,
            policy.Decide(action, shop, account, proofs, now, pending, enforcementEnabled))
        {
            Reevaluate = () => policy.Decide(
                action,
                shop,
                account,
                proofs,
                clock.GetUtcNow(),
                pending,
                enforcementOptions?.CurrentValue.EnforcementEnabled == true),
            EffectiveSuspension = LicenseProjectionPolicy.EffectiveSuspension(shop, account, now),
            ReleasedAccountRestriction = account?.ReleasedRevision ?? account?.PreviousReleaseRevision,
            ReleasedShopRestriction = Math.Max(shop?.ReleasedRevision ?? 0, shop?.ReopenedRevision ?? 0),
            UndatedTradingRestriction = HasUndatedTradingRestriction(shop, account),
            MemberAllowance = await ReadMemberAllowanceAsync(shop, action, enforcementEnabled, now, ct),
            AffiliationRequestId = shop?.AffiliationRequestId,
            AccountEvidenceId = account?.EvidenceId,
            ShopEvidenceId = shop?.EvidenceId,
        };
        return new Held<ShopLicenceLease>(lease, entry.PreviousTimeout);
    }

    /// <summary>
    /// Sets the brief lock budget, finds the shop's account, and takes the shared account lock and then the shop lock,
    /// in one round trip. Returns null, with nothing locked, when the transaction is not scoped to this shop.
    /// </summary>
    private async Task<FenceEntry?> LockShopAsync(Guid shopId, CancellationToken ct)
    {
        var budget = DatabaseLockTimeouts.Value(db, LockWait.Brief);

        // Each step reads the one before it, so the budget is in force before the first lock. An initial projection can
        // appear between the account read and the shop lock. The caller checks the binding again under the lock and
        // reports a change as busy, so we never lock shop then account. Do not compose over this query: PostgreSQL
        // could then drop the unread lock column.
        // Raw SQL reason: PostgreSQL transaction settings and advisory locks have no LINQ form, and their order matters.
        return (await db.Database.SqlQuery<FenceEntry>($"""
            WITH before AS MATERIALIZED (
                SELECT current_setting('lock_timeout') AS previous_timeout,
                    nullif(current_setting('app.active_shop_id', true), '')::uuid AS scope
            ), budgeted AS MATERIALIZED (
                SELECT previous_timeout, scope, set_config('lock_timeout', {budget}, true) AS budget FROM before
            ), bound AS MATERIALIZED (
                SELECT previous_timeout,
                    (SELECT s.account_id FROM public.shop_license_states s WHERE s.shop_id = {shopId}) AS account_id
                FROM budgeted WHERE scope = {shopId} AND budget IS NOT NULL
            )
            SELECT previous_timeout, account_id,
                public.take_merchant_licence_fence(account_id, {shopId}, true) IS NULL AS void_result
            FROM bound
            """).ToListAsync(ct)).SingleOrDefault();
    }

    private static bool HasUndatedTradingRestriction(ShopLicenseState? shop, AccountLicenseRestriction? account) =>
        shop?.State == "Closed" ||
            (shop?.State == "Suspended" && shop.SuspensionEffectiveAt is null) ||
            (account?.Restriction == "Trading" && account.SuspensionEffectiveAt is null);

    private async Task<int?> ReadMemberAllowanceAsync(
        ShopLicenseState? shop,
        LicenceAction action,
        bool enforcementEnabled,
        DateTimeOffset now,
        CancellationToken ct) =>
        shop is { TermId: { } term }
            && (shop.EnforcementActivatedAt is not null || enforcementEnabled)
            && action == LicenceAction.OperationalCapacity
            ? await AppliedAllowanceAsync(shop, term, now, ct) ?? shop.MemberAllowance
            : shop?.MemberAllowance;

    private static void ApplyExceptionCutoff(ShopLicenseState shop, DateTimeOffset end)
    {
        var nextEnd = shop.AccessEndsAt is { } current && current < end ? current : end;
        var nextBoundary = shop.NextBoundary is { } bound && bound < end ? bound : end;
        shop.Apply(shop.Revision, shop.UpstreamVerifiedAt, shop.State, shop.TermId, shop.Basis, shop.StartsAt,
            nextEnd, nextBoundary, shop.ShopCapacity, shop.MemberAllowance, shop.EvidenceId, shop.SuspensionMode,
            shop.SuspensionEffectiveAt, shop.SuspensionExplanation, shop.ReleasedRevision, shop.ReopenedRevision, shop.ClosureRevision);
    }

    private async Task<int?> AppliedAllowanceAsync(ShopLicenseState shop, Guid term, DateTimeOffset now, CancellationToken ct)
    {
        var reduced = await db.Set<AppliedShopReductionRecord>()
            .AsNoTracking()
            .Where(
                persistedRow => (((((persistedRow.ShopId == shop.ShopId
                && persistedRow.AccountId == shop.AccountId)
                && persistedRow.PredecessorTermId == term)
                && persistedRow.AffiliationId == shop.AffiliationRequestId)
                && persistedRow.StartsAt <= now)
                && persistedRow.PaidThrough > now))
            .OrderByDescending(persistedRow => persistedRow.Generation)
            .Take(1)
            .Select(persistedRow => (int?)persistedRow.Members)
            .SingleOrDefaultAsync(ct);
        if (reduced is not null)
        {
            return reduced;
        }

        var increased = await db.Set<AppliedShopCapacityRecord>()
            .AsNoTracking()
            .Where(
                persistedRow => ((((persistedRow.ShopId == shop.ShopId
                && persistedRow.AccountId == shop.AccountId)
                && persistedRow.TermId == term)
                && persistedRow.AffiliationId == shop.AffiliationRequestId)
                && persistedRow.PaidThrough > now))
            .OrderByDescending(persistedRow => persistedRow.Revision)
            .Take(1)
            .Select(persistedRow => (int?)persistedRow.Members)
            .SingleOrDefaultAsync(ct);
        if (increased is not null)
        {
            return increased;
        }

        return await db.Set<AppliedShopReductionRecord>()
            .AsNoTracking()
            .Where(
                persistedRow => (((((persistedRow.ShopId == shop.ShopId
                && persistedRow.AccountId == shop.AccountId)
                && persistedRow.SuccessorTermId == term)
                && persistedRow.AffiliationId == shop.AffiliationRequestId)
                && persistedRow.StartsAt <= now)
                && persistedRow.PaidThrough > now))
            .OrderByDescending(persistedRow => persistedRow.Generation)
            .Take(1)
            .Select(persistedRow => (int?)persistedRow.Members)
            .SingleOrDefaultAsync(ct);
    }

    // The account head may rest on a sibling shop's evidence, which row security rightly hides from this shop.
    internal async Task<LicenseProofIssuance?> ReadProofIssuanceAsync(
        Guid shopId,
        CancellationToken ct) =>
        (await db.MerchantLicenceProofIssuance(shopId)
        .AsNoTracking()
        .Select(
            persistedRow => new LicenseProofIssuance(
            (DateTimeOffset?)persistedRow.ShopIssuedAt,
            (DateTimeOffset?)persistedRow.AccountIssuedAt))
        .ToListAsync(ct)).SingleOrDefault();

    private Task<ErrorOr<T>> WithinBudgetAsync<T>(Func<Task<ErrorOr<T>>> acquire, CancellationToken ct) =>
        WithinSavepointAsync<T>(async () =>
        {
            var previous = await db.ReadLockTimeoutAsync(ct);
            await db.SetLockTimeoutAsync(LockWait.Brief, ct);
            var result = await acquire();
            return result.IsError ? result.Errors : new Held<T>(result.Value, previous);
        }, ct);

    private async Task<ErrorOr<T>> WithinSavepointAsync<T>(Func<Task<ErrorOr<Held<T>>>> acquire, CancellationToken ct)
    {
        var transaction = Transaction;
        await transaction.CreateSavepointAsync(Savepoint, ct);
        ErrorOr<Held<T>> result;
        try
        {
            result = await acquire();
        }
        catch (Exception error) when (error.GetBaseException() is PostgresException { SqlState: PostgresErrorCodes.LockNotAvailable })
        {
            result = LicenceErrors.Busy;
        }
        catch
        {
            await UndoAsync(transaction);
            throw;
        }

        // PostgreSQL aborts a transaction on a lock timeout. Rollback also restores lock_timeout
        // and releases any partial locks; successful locks survive savepoint release until commit.
        if (result.IsError)
        {
            await UndoAsync(transaction);
            return result.Errors;
        }

        await RestoreTimeoutAndReleaseAsync(result.Value.PreviousTimeout);
        return result.Value.Value;
    }

    private IDbContextTransaction Transaction => db.Database.CurrentTransaction
        ?? throw new InvalidOperationException("The shop licence fence requires an open transaction.");

    private Task<bool> LockAsync(
        Guid? accountId,
        Guid shopId,
        bool shared,
        CancellationToken ct) => db.TakeMerchantLicenceFence(accountId, shopId, shared)
        .SingleAsync(ct);

    // Cancellation must not leave the brief budget or the savepoint in the caller's open transaction.
    // Raw SQL reason: PostgreSQL restores the caller's exact lock timeout and releases the savepoint in one round trip.
    private Task<int> RestoreTimeoutAndReleaseAsync(string previousTimeout) =>
        db.Database.ExecuteSqlAsync(
            $"SELECT set_config('lock_timeout', {previousTimeout}, true); RELEASE SAVEPOINT shop_licence_fence",
            CancellationToken.None);

    private static async Task UndoAsync(IDbContextTransaction transaction)
    {
        await transaction.RollbackToSavepointAsync(Savepoint, CancellationToken.None);
        await transaction.ReleaseSavepointAsync(Savepoint, CancellationToken.None);
    }

    private sealed record FenceEntry(string PreviousTimeout, Guid? AccountId);

    private readonly record struct Held<T>(T Value, string PreviousTimeout);
}
