using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Domain.Interfaces.Repositories;

public interface IPurchaseOrderReceiptSequenceRepository : IRepository<PurchaseOrderReceiptSequence>
{
    Task<PurchaseOrderReceiptSequence> GetOrCreateByShopAndYearAsync(
        Guid shopId,
        int year,
        CancellationToken cancellationToken = default);
}
