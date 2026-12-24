using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Suppliers.DTOs;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Suppliers.Queries.GetSupplier;

public sealed class GetSupplierQueryHandler(IUserRepository users, ISupplierRepository suppliers, ISupplierLedgerEntryRepository ledger)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<SupplierDto>> HandleAsync(GetSupplierQuery query, CancellationToken cancellationToken)
    {
        var user = await users.GetByIdWithDetailsAsync(query.UserId, cancellationToken);
        if (user is null)
        {
            return Errors.Auth.UserNotFound;
        }

        var membership = user.ShopMemberships.FirstOrDefault(m => m.ShopId == query.ShopId && m.IsActive);
        if (membership is null)
        {
            return Errors.Shop.MembershipNotFound;
        }

        var supplier = (await suppliers.FindAsync(
            s => s.ShopId == query.ShopId && s.Id == query.SupplierId,
            cancellationToken)).SingleOrDefault();
        if (supplier is null || supplier.ShopId != query.ShopId)
        {
            return Errors.Supplier.SupplierNotFound;
        }

        return (await SupplierReadMapping.EnrichAsync(membership, [supplier], ledger, cancellationToken))[0];
    }
#pragma warning restore CA1062
}
