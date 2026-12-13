using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class StockCountRepository(ApplicationDbContext context)
    : RepositoryBase<StockCount>(context), IStockCountRepository;
