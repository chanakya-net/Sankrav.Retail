using ErrorOr;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Customers.Queries.SearchCustomers;

/// <summary>Active customers for the till's picker: one bounded read, without balances or shop totals.</summary>
public sealed class SearchCustomersQueryHandler(ICustomerRepository customers)
{
    private const int MaxMatches = 20;

    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<CustomerSearchDto>> HandleAsync(SearchCustomersQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var matches = await customers.SearchActiveAsync(query.ShopId, query.Search, MaxMatches, cancellationToken);
        return new CustomerSearchDto(matches);
    }
}
