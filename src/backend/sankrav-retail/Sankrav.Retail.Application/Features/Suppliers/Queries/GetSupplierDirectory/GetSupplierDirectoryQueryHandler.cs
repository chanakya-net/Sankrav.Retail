using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Suppliers.DTOs;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Suppliers.Queries.GetSupplierDirectory;

public sealed class GetSupplierDirectoryQueryHandler(
    IUserRepository users,
    ISupplierRepository suppliers,
    ISupplierLedgerEntryRepository ledger)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<SupplierDirectoryDto>> HandleAsync(GetSupplierDirectoryQuery query, CancellationToken cancellationToken)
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

        var page = await suppliers.GetDirectoryAsync(query.ShopId, query.Filter, query.IncludeSystem, cancellationToken);
        var items = await SupplierReadMapping.EnrichAsync(membership, page.Items, ledger, cancellationToken);
        var summary = await suppliers.GetDirectorySummaryAsync(query.ShopId, query.IncludeSystem, cancellationToken);
        if (!SupplierReadMapping.SeesBalances(membership))
        {
            summary = summary with { PendingPayables = null };
        }

        return new SupplierDirectoryDto(items, page.TotalCount, page.PageNumber, page.PageSize, summary);
    }
#pragma warning restore CA1062
}
