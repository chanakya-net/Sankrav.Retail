using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class DiscountRuleRepository(ApplicationDbContext context)
    : RepositoryBase<DiscountRule>(context), IDiscountRuleRepository
{
    private IQueryable<DiscountRule> ActiveRules(Guid shopId, DateTimeOffset now) =>
        DbSet
            .AsNoTracking()
            .Where(r => r.ShopId == shopId
                && r.IsActive
                && (r.StartsAt == null || r.StartsAt <= now)
                && (r.EndsAt == null || r.EndsAt > now));

    public async Task<IReadOnlyDictionary<Guid, decimal>> GetActiveBatchPercentagesAsync(
        Guid shopId,
        Guid[] batchIds,
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        await ActiveRules(shopId, now)
            .Where(r => r.RuleType == DiscountRuleType.BatchPercentage
                && r.InventoryBatchId.HasValue
                && batchIds.Contains(r.InventoryBatchId.Value))
            .GroupBy(r => r.InventoryBatchId!.Value)
            .Select(group => new { BatchId = group.Key, Percentage = group.Max(r => r.Percentage) })
            .ToDictionaryAsync(row => row.BatchId, row => row.Percentage, cancellationToken);

    public IAsyncEnumerable<DiscountRule> StreamActiveByShopAsync(
        Guid shopId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var rules = ActiveRules(shopId, now);
        return KeysetPages.StreamAsync(
            rules.OrderBy(r => r.Name).ThenBy(r => r.Id),
            last => r => EF.Functions.GreaterThan(
                ValueTuple.Create(r.Name, r.Id), ValueTuple.Create(last.Name, last.Id)),
            cancellationToken);
    }

    public async Task<IReadOnlyList<DiscountRule>> GetByShopAsync(
        Guid shopId,
        CancellationToken cancellationToken = default) =>
        await DbSet
            .Where(r => r.ShopId == shopId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DiscountRule>> GetActiveByShopAsync(
        Guid shopId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        await ActiveRules(shopId, now)
            .OrderBy(r => r.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DiscountRule>> GetUpcomingByShopAsync(
        Guid shopId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        await DbSet
            .Where(r => r.ShopId == shopId
                && r.IsActive
                && r.StartsAt != null
                && r.StartsAt > now)
            .OrderBy(r => r.StartsAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DiscountRule>> GetActiveByBatchAsync(
        Guid shopId,
        Guid batchId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        await DbSet
            .Where(r => r.ShopId == shopId
                && r.InventoryBatchId == batchId
                && r.IsActive
                && (r.StartsAt == null || r.StartsAt <= now)
                && (r.EndsAt == null || r.EndsAt > now))
            .OrderBy(r => r.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DiscountRule>> GetAllActiveByBatchAsync(
        Guid shopId,
        Guid batchId,
        CancellationToken cancellationToken = default) =>
        await DbSet
            .Where(r => r.ShopId == shopId
                && r.InventoryBatchId == batchId
                && r.IsActive)
            .OrderBy(r => r.StartsAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<DiscountRule>> GetDisabledByShopAsync(
        Guid shopId,
        CancellationToken cancellationToken = default) =>
        await DbSet
            .Where(r => r.ShopId == shopId && !r.IsActive)
            .OrderByDescending(r => r.DisabledAt)
            .ToListAsync(cancellationToken);
}
