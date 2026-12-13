using ErrorOr;
using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Application.Features.Inventory.Services;

public interface ISupplierResolver
{
    Task<ErrorOr<Supplier>> ResolveAsync(Guid shopId, Guid? requestedSupplierId, CancellationToken cancellationToken);
}
