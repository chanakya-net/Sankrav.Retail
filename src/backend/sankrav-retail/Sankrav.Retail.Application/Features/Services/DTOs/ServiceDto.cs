using Sankrav.Retail.Application.Common.Gst;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Services.DTOs;

public sealed record ServiceDto(
    Guid ServiceId,
    string Code,
    string Name,
    string? Description,
    decimal Price,
    string? HsnCode,
    decimal TaxRatePercent,
    bool TaxIncluded,
    bool IsActive,
    GstSupplyClass SupplyClass = GstSupplyClass.Taxable)
{
    internal static ServiceDto From(Service service) =>
        new(
            service.Id,
            service.Code,
            service.Name,
            service.Description,
            service.Price,
            service.HsnCode,
            service.TaxRatePercent,
            service.TaxIncluded,
            service.IsActive,
            service.SupplyClass);
}

public sealed record ServiceCatalogResultDto(
    IReadOnlyList<ServiceDto> Services,
    GstGapCounts GstGaps);
