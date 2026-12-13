using Sankrav.Retail.Domain.Entities;
namespace Sankrav.Retail.Domain.Interfaces.Repositories;

public interface IPurchaseReceiptReversalRepository : IRepository<PurchaseReceiptReversal>
{
    Task<IReadOnlyList<PurchaseReceiptReversal>> GetByReceiptsAsync(
        Guid shopId,
        IReadOnlyCollection<Guid> ids,
        CancellationToken cancellationToken);
}
