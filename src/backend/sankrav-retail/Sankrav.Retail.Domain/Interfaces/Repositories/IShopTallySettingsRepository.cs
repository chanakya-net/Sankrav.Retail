using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Domain.Interfaces.Repositories;

public interface IShopTallySettingsRepository
{
    Task<ShopTallySettings?> GetAsync(Guid shopId, CancellationToken ct = default);
    void Add(ShopTallySettings settings);
}
