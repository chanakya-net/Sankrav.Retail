using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Domain.ValueObjects;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed partial class Gstr3bAdjustmentRepository(ApplicationDbContext context) : IGstr3bAdjustmentRepository
{
    public Task<Gstr3bAdjustmentSource?> GetAsync(Guid shopId, Guid adjustmentId, CancellationToken ct) =>
        (from adjustment in context.Gstr3bAdjustments.AsNoTracking()
         join period in context.GstReturnPeriods.AsNoTracking()
             on new { adjustment.ShopId, Id = adjustment.ReturnPeriodId } equals new { period.ShopId, period.Id }
         where adjustment.ShopId == shopId && adjustment.Id == adjustmentId && period.ReturnType == GstReturnType.Gstr3b
         select new Gstr3bAdjustmentSource(
             adjustment,
             new GstReturnPeriodKey(shopId, period.Gstin, period.ReturnType, period.PeriodKind, period.PeriodStart, period.PeriodEnd)))
        .SingleOrDefaultAsync(ct);

    public Task<bool> HasReversalAsync(Guid shopId, Guid periodId, Guid adjustmentId, CancellationToken ct) =>
        context.Gstr3bAdjustments.AnyAsync(
            item => item.ShopId == shopId && item.ReturnPeriodId == periodId && item.ReversesAdjustmentId == adjustmentId,
            ct);

    public async Task AddAsync(Gstr3bAdjustment adjustment, CancellationToken ct)
    {
        await context.Gstr3bAdjustments.AddAsync(adjustment, ct);
    }
}
