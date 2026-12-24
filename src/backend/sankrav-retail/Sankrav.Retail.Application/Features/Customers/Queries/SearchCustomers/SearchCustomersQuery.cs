using Sankrav.Retail.Domain.ReadModels;

namespace Sankrav.Retail.Application.Features.Customers.Queries.SearchCustomers;

public sealed record SearchCustomersQuery(Guid ShopId, string? Search);

public sealed record CustomerSearchDto(IReadOnlyList<CustomerSearchMatch> Items);
