using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class ShopSetupPreferencesRepository(ApplicationDbContext db) : IShopSetupPreferencesRepository
{
    public Task<ShopSetupPreferences?> GetAsync(Guid shopId, CancellationToken ct) =>
        db.Set<ShopSetupPreferences>().SingleOrDefaultAsync(p => p.ShopId == shopId, ct);

    public void Add(ShopSetupPreferences preferences) => db.Add(preferences);
}
