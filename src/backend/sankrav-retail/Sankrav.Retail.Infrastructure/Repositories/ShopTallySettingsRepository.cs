using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class ShopTallySettingsRepository(ApplicationDbContext db) : IShopTallySettingsRepository
{
    public Task<ShopTallySettings?> GetAsync(Guid shopId, CancellationToken ct = default) =>
        db.Set<ShopTallySettings>().SingleOrDefaultAsync(settings => settings.ShopId == shopId, ct);

    public void Add(ShopTallySettings settings) =>
        db.Add(settings);
}
