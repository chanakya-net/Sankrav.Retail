using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.ReadModels;
using Sankrav.Retail.Domain.ValueObjects;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class CustomerRepository(ApplicationDbContext context)
    : RepositoryBase<Customer>(context), ICustomerRepository
{

    public async Task<PartyDirectoryPage<Customer>> GetDirectoryAsync(
        Guid shopId,
        PartyDirectoryQuery query,
        CancellationToken cancellationToken = default)
    {
        var parties = Matching(shopId, query.Search);
        var status = query.Status.Trim().ToLowerInvariant();
        if (status != "all")
        {
            parties = parties.Where(p => p.IsActive == (status == "active"));
        }

        var count = await parties.CountAsync(cancellationToken);
        var items = await parties.OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Skip(checked((query.PageNumber - 1) * query.PageSize)).Take(query.PageSize).ToListAsync(cancellationToken);
        return new(items, count, query.PageNumber, query.PageSize);
    }

    public async Task<IReadOnlyList<CustomerSearchMatch>> SearchActiveAsync(
        Guid shopId,
        string? search,
        int limit,
        CancellationToken cancellationToken = default) =>
        await Matching(shopId, search)
            .Where(p => p.IsActive)
            .OrderBy(p => p.Name)
            .ThenBy(p => p.Id)
            .Take(limit)
            .Select(p => new CustomerSearchMatch(p.Id, p.Name, p.PhoneNumber))
            .ToListAsync(cancellationToken);

    private IQueryable<Customer> Matching(Guid shopId, string? search)
    {
        var parties = DbSet.AsNoTracking().Where(p => p.ShopId == shopId);
        var term = search?.Trim();
        if (string.IsNullOrEmpty(term))
        {
            return parties;
        }

        var pattern = PartyDirectorySearch.Pattern(term);
        return parties.Where(p => EF.Functions.ILike(p.Name, pattern, "\\")
            || EF.Functions.ILike(p.PhoneNumber, pattern, "\\")
            || EF.Functions.ILike((p.Address ?? ""), pattern, "\\")
            || EF.Functions.ILike(p.Id.ToString(), pattern, "\\"));
    }

    public async Task<CustomerDirectorySummary> GetDirectorySummaryAsync(
        Guid shopId,
        UtcDateWindow month,
        CancellationToken cancellationToken = default)
    {
        var parties = DbSet.AsNoTracking().Where(p => p.ShopId == shopId);
        var summary = await parties.GroupBy(_ => 1)
            .Select(g => new { Total = g.Count(), Credit = g.Sum(p => p.CreditLimit), WithCredit = g.Count(p => p.CreditLimit > 0m) })
            .SingleOrDefaultAsync(cancellationToken);
        var balances = await PartyLedgerQueries.Customers(Context.Set<CustomerLedgerEntry>()
                .Where(e => e.ShopId == shopId && parties.Any(p => p.Id == e.CustomerId)))
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Outstanding = g.Sum(b => b.Amount > 0m ? b.Amount : 0m),
                OutstandingCount = g.Count(b => b.Amount > 0m),
                Unknown = g.Sum(b => b.UnknownTypes)
            })
            .SingleOrDefaultAsync(cancellationToken);
        PartyLedgerQueries.RejectUnknown(balances?.Unknown ?? 0);
        var sales = Context.Set<Sale>().Where(s => s.ShopId == shopId && s.CustomerId != null
            && DbSet.Any(p => p.ShopId == shopId && p.Id == s.CustomerId));
        var revenue = await sales.Where(s => s.SoldAt >= month.StartInclusive && s.SoldAt < month.EndExclusive)
            .SumAsync(s => s.TotalAmount, cancellationToken);
        var cancelled = await (from c in Context.Set<SaleCancellation>()
                               join s in sales on new { c.ShopId, c.SaleId } equals new { s.ShopId, SaleId = s.Id }
                               where c.ShopId == shopId && c.CancelledAt >= month.StartInclusive && c.CancelledAt < month.EndExclusive
                               select c.TotalAmount).SumAsync(cancellationToken);
        return new(summary?.Total ?? 0, balances?.Outstanding ?? 0m, balances?.OutstandingCount ?? 0,
            summary?.Credit ?? 0m, summary?.WithCredit ?? 0, revenue - cancelled);
    }

    public IAsyncEnumerable<Customer> StreamActiveByShopAsync(Guid shopId, CancellationToken cancellationToken = default)
    {
        var customers = DbSet.AsNoTracking().Where(c => c.ShopId == shopId && c.IsActive);
        return KeysetPages.StreamAsync(
            customers.OrderBy(c => c.Name).ThenBy(c => c.Id),
            last => c => EF.Functions.GreaterThan(
                ValueTuple.Create(c.Name, c.Id), ValueTuple.Create(last.Name, last.Id)),
            cancellationToken);
    }

    public async Task<IReadOnlyList<Customer>> GetByShopIdAsync(Guid shopId, CancellationToken cancellationToken = default) =>
        await DbSet
            .Where(c => c.ShopId == shopId)
            .OrderBy(c => c.Name)
            .ToListAsync(cancellationToken);

    public async Task<Customer?> GetByShopAndIdAsync(Guid shopId, Guid customerId, CancellationToken cancellationToken = default) =>
        await DbSet
            .FirstOrDefaultAsync(c => c.ShopId == shopId && c.Id == customerId, cancellationToken);

    public async Task<Customer?> GetByShopAndPhoneAsync(Guid shopId, string phoneNumber, CancellationToken cancellationToken = default)
    {
        var normalizedPhoneNumber = phoneNumber.Trim();

        return await DbSet
            .FirstOrDefaultAsync(c => c.ShopId == shopId && c.PhoneNumber == normalizedPhoneNumber, cancellationToken);
    }


    public async Task<RowLockOutcome> LockForCreditAsync(Guid shopId, Guid customerId, CancellationToken cancellationToken = default)
    {
        if (!Context.Database.IsNpgsql())
        {
            return await DbSet.AnyAsync(c => c.Id == customerId && c.ShopId == shopId, cancellationToken)
                ? RowLockOutcome.Acquired
                : RowLockOutcome.NotFound;
        }

        if (Context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("The customer credit lock must be taken inside a transaction.");
        }

        await Context.SetLocalConfigAsync("lock_timeout", DatabaseLockTimeouts.Value(Context, LockWait.Standard), cancellationToken);

        List<Guid> locked;
        try
        {
            // NO KEY UPDATE, as payments and returns take it: credit decisions, payments and returns
            // on one account exclude one another, and a customer edit (an UPDATE) waits for them.
            locked = await Context
                .Set<Sankrav.Retail.Domain.Entities.Customer>()
                .Where(row => row.Id == customerId
                && row.ShopId == shopId)
                .ForNoKeyUpdate()
                .Select(row => row.Id)
                .ToListAsync(cancellationToken);
        }
        // Npgsql counts a lock timeout as transient, so the execution strategy hands it back wrapped.
        catch (Exception ex) when (PostgresLockFailures.IsLockTimeout(ex))
        {
            // The statement failed, so the transaction is now aborted; the caller rolls it back.
            return RowLockOutcome.TimedOut;
        }

        // The budget is for this lock only: the invoice series, credit notes and batches locked
        // later in the posting keep the default wait they had before.
        // Raw SQL reason: PostgreSQL lock_timeout preserves this operation's existing wait budget and restoration boundaries.
        await Context.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout TO DEFAULT", cancellationToken);

        return locked.Count == 0 ? RowLockOutcome.NotFound : RowLockOutcome.Acquired;
    }

    public async Task<Customer?> GetCurrentAsync(Guid shopId, Guid customerId, CancellationToken cancellationToken = default) =>
        await DbSet
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.ShopId == shopId && c.Id == customerId, cancellationToken);
}
