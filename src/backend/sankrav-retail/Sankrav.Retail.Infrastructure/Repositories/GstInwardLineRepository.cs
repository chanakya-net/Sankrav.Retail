using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class GstInwardLineRepository(ApplicationDbContext db) : IGstInwardLineRepository
{
    public Task AddRangeAsync(IReadOnlyList<GstInwardLine> rows, CancellationToken ct) =>
        db.Set<GstInwardLine>().AddRangeAsync(rows, ct);

    public async Task<IReadOnlyList<GstInwardLine>> GetOriginalsAsync(Guid shopId, Guid billId, CancellationToken ct) =>
        await db.Set<GstInwardLine>().AsNoTracking()
            .Where(line => line.ShopId == shopId && line.SupplierBillId == billId && line.EntryKind == GstProjectionEntryKind.Original)
            .ToListAsync(ct);
}
