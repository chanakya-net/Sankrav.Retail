using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class PurchaseReceiptValueRepository(ApplicationDbContext context)
    : RepositoryBase<PurchaseReceiptValue>(context), IPurchaseReceiptValueRepository
{
    public async Task<PurchaseReceiptValue?> GetByBatchAsync(
        Guid shopId,
        Guid inventoryBatchId,
        CancellationToken cancellationToken = default) =>
        await DbSet.SingleOrDefaultAsync(r => r.ShopId == shopId && r.InventoryBatchId == inventoryBatchId, cancellationToken);

    public async Task<IReadOnlyList<PurchaseReceiptValue>> GetByBatchIdsAsync(
        Guid shopId,
        IReadOnlyCollection<Guid> batchIds,
        CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking()
            .Where(r => r.ShopId == shopId && batchIds.Contains(r.InventoryBatchId))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<PurchaseReceiptValue>> GetByShopAsync(Guid shopId, CancellationToken cancellationToken = default) =>
        await DbSet.AsNoTracking().Where(r => r.ShopId == shopId).ToListAsync(cancellationToken);
}
