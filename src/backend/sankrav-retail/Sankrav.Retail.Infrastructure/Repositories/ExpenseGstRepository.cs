using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class ExpenseGstRepository(ApplicationDbContext db) : IExpenseGstRepository
{
    public Task<ExpenseGstDetail?> GetAsync(Guid shopId, Guid expenseId, CancellationToken ct) =>
        db.ExpenseGstDetails.AsNoTracking()
            .SingleOrDefaultAsync(detail => detail.ShopId == shopId && detail.ExpenseId == expenseId, ct);

    public Task<GstInwardLine?> GetOriginalInwardLineAsync(Guid shopId, Guid expenseId, CancellationToken ct) =>
        db.GstInwardLines.AsNoTracking()
            .SingleOrDefaultAsync(line =>
                line.ShopId == shopId && line.ExpenseId == expenseId && line.EntryKind == GstProjectionEntryKind.Original, ct);

    public async Task AddAsync(ExpenseGstDetail detail, CancellationToken ct) =>
        await db.ExpenseGstDetails.AddAsync(detail, ct);
}
