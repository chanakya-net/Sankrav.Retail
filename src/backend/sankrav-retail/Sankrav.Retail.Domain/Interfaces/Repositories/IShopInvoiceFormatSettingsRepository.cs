using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Domain.Interfaces.Repositories;

public interface IShopInvoiceFormatSettingsRepository
{
    Task<ShopInvoiceFormatSettings?> GetAsync(Guid shopId, CancellationToken ct = default);
    void Add(ShopInvoiceFormatSettings settings);
}
