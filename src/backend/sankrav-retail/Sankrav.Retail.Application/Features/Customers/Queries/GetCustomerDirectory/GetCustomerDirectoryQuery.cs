using Sankrav.Retail.Domain.ReadModels;
using Sankrav.Retail.Application.Features.Customers.DTOs;

namespace Sankrav.Retail.Application.Features.Customers.Queries.GetCustomerDirectory;

public sealed record GetCustomerDirectoryQuery(Guid ShopId, PartyDirectoryQuery Filter);
public sealed record CustomerDirectoryDto(
    IReadOnlyList<CustomerDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize,
    CustomerDirectorySummary Summary);
