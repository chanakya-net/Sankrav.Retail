using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Suppliers.DTOs;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Suppliers.Queries.GetSuppliers;

public sealed class GetSuppliersQueryHandler(
    IUserRepository userRepository,
    ISupplierRepository supplierRepository,
    ISupplierLedgerEntryRepository supplierLedgerEntryRepository)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<IReadOnlyList<SupplierDto>>> HandleAsync(GetSuppliersQuery query, CancellationToken cancellationToken)
    {
        var caller = await userRepository.GetByIdWithDetailsAsync(query.UserId, cancellationToken);
        if (caller is null)
        {
            return Errors.Auth.UserNotFound;
        }

        var callerMembership = caller.ShopMemberships.FirstOrDefault(sm => sm.ShopId == query.ActiveShopId && sm.IsActive);
        if (callerMembership is null)
        {
            return Errors.Shop.MembershipNotFound;
        }

        var suppliers = await supplierRepository.GetByShopIdAsync(query.ActiveShopId, query.IncludeSystem, cancellationToken);

        return (await SupplierReadMapping.EnrichAsync(
            query.ActiveShopId,
            suppliers,
            supplierLedgerEntryRepository,
            cancellationToken)).ToErrorOr();
    }
#pragma warning restore CA1062
}
