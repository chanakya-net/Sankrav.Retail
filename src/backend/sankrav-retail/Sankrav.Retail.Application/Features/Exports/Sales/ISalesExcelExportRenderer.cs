using Sankrav.Retail.Application.Features.Exports.Sales.DTOs;
using Sankrav.Retail.Application.Features.Exports.Sales.Services;

namespace Sankrav.Retail.Application.Features.Exports.Sales;

public interface ISalesExcelExportRenderer
{
    Task<SalesExportResult> RenderAsync(SalesExportDatasetDto dataset, CancellationToken cancellationToken);

    Task WriteToStreamAsync(
        SalesExportDatasetDto dataset,
        Stream destination,
        CancellationToken cancellationToken);

    Task WriteToStreamAsync(
        SalesExportMetadataDto metadata,
        IExportReadSnapshot snapshot,
        Guid shopId,
        ExportWindow window,
        Stream destination,
        CancellationToken cancellationToken);
}
