using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Time;
using Sankrav.Retail.Application.Features.Customers.DTOs;
using Sankrav.Retail.Application.Features.Customers.Queries.GetCustomers;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Customers.Queries.GetCustomer;

public sealed class GetCustomerQueryHandler(ICustomerRepository customers, ICustomerLedgerEntryRepository ledger,
    ISaleRepository sales, IShopRepository shops, IBusinessClock clock)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<CustomerDto>> HandleAsync(GetCustomerQuery query, CancellationToken cancellationToken)
    {
        var customer = await customers.GetByShopAndIdAsync(query.ShopId, query.CustomerId, cancellationToken);
        if (customer is null)
        {
            return Errors.Customer.CustomerNotFound;
        }

        var enriched = await new GetCustomersQueryHandler(
            customers,
            ledger,
            sales,
            shops,
            clock).EnrichAsync(query.ShopId, [customer], cancellationToken);
        return enriched.IsError ? enriched.Errors : enriched.Value[0].ToErrorOr();
    }
#pragma warning restore CA1062
}
