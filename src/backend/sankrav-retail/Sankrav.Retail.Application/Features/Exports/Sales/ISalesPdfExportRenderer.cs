using Sankrav.Retail.Application.Features.Exports.Sales.DTOs;

namespace Sankrav.Retail.Application.Features.Exports.Sales;

public interface ISalesPdfExportRenderer
{
    Task<SalesExportResult> RenderAsync(SalesExportDatasetDto dataset, CancellationToken cancellationToken);

    Task WriteToStreamAsync(
        SalesExportDatasetDto dataset,
        Stream destination,
        CancellationToken cancellationToken);
}
