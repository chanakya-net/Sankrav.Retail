using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class ReconciliationCaseEventRepository(ApplicationDbContext context)
    : RepositoryBase<ReconciliationCaseEvent>(context), IReconciliationCaseEventRepository
{
    public async Task<IReadOnlyList<ReconciliationCaseEvent>> GetByCaseAsync(
        Guid shopId,
        Guid caseId,
        CancellationToken cancellationToken) =>
        await DbSet
            .AsNoTracking()
            .Where(e => e.ShopId == shopId && e.CaseId == caseId)
            .OrderBy(e => e.OccurredAt)
            .ThenBy(e => e.CreatedAt)
            .ToListAsync(cancellationToken);
}
