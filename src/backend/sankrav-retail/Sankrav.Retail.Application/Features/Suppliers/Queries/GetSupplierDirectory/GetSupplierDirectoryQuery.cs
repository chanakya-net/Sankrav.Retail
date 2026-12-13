using Sankrav.Retail.Domain.ReadModels;
using Sankrav.Retail.Application.Features.Suppliers.DTOs;

namespace Sankrav.Retail.Application.Features.Suppliers.Queries.GetSupplierDirectory;

public sealed record GetSupplierDirectoryQuery(Guid UserId, Guid ShopId, PartyDirectoryQuery Filter, bool IncludeSystem = true);
public sealed record SupplierDirectoryDto(
    IReadOnlyList<SupplierDto> Items,
    int TotalCount,
    int PageNumber,
    int PageSize,
    SupplierDirectorySummary Summary);
