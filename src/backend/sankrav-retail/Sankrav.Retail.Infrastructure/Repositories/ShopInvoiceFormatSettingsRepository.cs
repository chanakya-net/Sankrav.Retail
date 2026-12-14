using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class ShopInvoiceFormatSettingsRepository(ApplicationDbContext db) : IShopInvoiceFormatSettingsRepository
{
    public Task<ShopInvoiceFormatSettings?> GetAsync(Guid shopId, CancellationToken ct = default) =>
        db.Set<ShopInvoiceFormatSettings>().SingleOrDefaultAsync(settings => settings.ShopId == shopId, ct);

    public void Add(ShopInvoiceFormatSettings settings) =>
        db.Add(settings);
}
