using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class InvoiceLeaseRepository : RepositoryBase<InvoiceLease>, IInvoiceLeaseRepository
{
    public InvoiceLeaseRepository(ApplicationDbContext context) : base(context)
    {
    }

    public IAsyncEnumerable<InvoiceLease> StreamActiveByShopAsync(
        Guid shopId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        var leases = DbSet.AsNoTracking().Where(l => l.ShopId == shopId && l.ExpiresAt > now);
        return KeysetPages.StreamAsync(
            leases.OrderBy(l => l.ExpiresAt).ThenBy(l => l.Id),
            last => l => EF.Functions.GreaterThan(
                ValueTuple.Create(l.ExpiresAt, l.Id), ValueTuple.Create(last.ExpiresAt, last.Id)),
            cancellationToken);
    }

    public async Task<IReadOnlyList<InvoiceLease>> GetActiveByShopAsync(
        Guid shopId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        await DbSet
            .AsNoTracking()
            .Where(l => l.ShopId == shopId && l.ExpiresAt > now)
            .OrderBy(l => l.ExpiresAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<InvoiceLease>> GetActiveByDeviceAsync(
        Guid shopId,
        string deviceId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default) =>
        await DbSet
            .AsNoTracking()
            .Where(l => l.ShopId == shopId
                && l.DeviceId == deviceId
                && l.ExpiresAt > now)
            .OrderBy(l => l.ExpiresAt)
            .ToListAsync(cancellationToken);

    public async Task<InvoiceLease?> FindReservedRangeAsync(
        Guid shopId,
        string deviceId,
        string invoiceNumber,
        CancellationToken cancellationToken = default)
    {
        var leases = await DbSet
            .AsNoTracking()
            .Where(l => l.ShopId == shopId && l.DeviceId == deviceId && invoiceNumber.StartsWith(l.Prefix))
            .OrderBy(l => l.ReservedAt)
            .ToListAsync(cancellationToken);

        return leases.FirstOrDefault(l =>
            int.TryParse(invoiceNumber[l.Prefix.Length..], out var number)
            && number >= l.RangeStart
            && number <= l.RangeEnd);
    }
}
