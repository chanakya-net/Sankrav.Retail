using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Domain.Interfaces.Repositories;

public interface IShopSetupPreferencesRepository
{
    Task<ShopSetupPreferences?> GetAsync(Guid shopId, CancellationToken ct);
    void Add(ShopSetupPreferences preferences);
}
