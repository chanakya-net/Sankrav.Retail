using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class ShopGstFilingProfileRepository(ApplicationDbContext db) : IShopGstFilingProfileRepository
{
    public async Task<IReadOnlyList<ShopGstFilingProfileRevision>> ListAsync(
        Guid shopId,
        CancellationToken cancellationToken = default)
    {
        return await db.ShopGstFilingProfileRevisions
            .AsNoTracking()
            .Where(revision => revision.ShopId == shopId)
            .OrderBy(revision => revision.Revision)
            .ToListAsync(cancellationToken);
    }

    public void Add(ShopGstFilingProfileRevision revision) =>
        db.ShopGstFilingProfileRevisions.Add(revision);
}
