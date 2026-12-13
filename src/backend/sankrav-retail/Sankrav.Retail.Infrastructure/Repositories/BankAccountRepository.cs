using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class BankAccountRepository(ApplicationDbContext context)
    : RepositoryBase<BankAccount>(context), IBankAccountRepository
{
    public async Task<IReadOnlyList<BankAccount>> GetByShopIdAsync(Guid shopId, CancellationToken cancellationToken = default) =>
        await DbSet
            .Where(ba => ba.ShopId == shopId)
            .OrderBy(ba => ba.BankName)
            .ToListAsync(cancellationToken);
}
