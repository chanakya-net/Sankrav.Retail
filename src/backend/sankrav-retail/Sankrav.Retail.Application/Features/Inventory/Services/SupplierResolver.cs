using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Inventory.Services;

internal sealed class SupplierResolver(ISupplierRepository supplierRepository) : ISupplierResolver
{
    public async Task<ErrorOr<Supplier>> ResolveAsync(Guid shopId, Guid? requestedSupplierId, CancellationToken cancellationToken)
    {
        if (requestedSupplierId is Guid supplierId)
        {
            var supplier = await supplierRepository.GetByIdAsync(supplierId, cancellationToken);
            if (supplier is null || supplier.ShopId != shopId)
            {
                return Errors.Supplier.SupplierNotFound;
            }

            return supplier;
        }

        var systemSupplier = await supplierRepository.GetSystemByShopIdAsync(shopId, cancellationToken);
        if (systemSupplier is null)
        {
            return Errors.Supplier.SystemSupplierNotFound;
        }

        return systemSupplier;
    }
}
