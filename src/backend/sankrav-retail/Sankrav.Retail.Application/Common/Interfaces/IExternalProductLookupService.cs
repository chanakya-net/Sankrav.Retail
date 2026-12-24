using ErrorOr;

namespace Sankrav.Retail.Application.Common.Interfaces;

public interface IExternalProductLookupService
{
    Task<ErrorOr<ExternalProductLookupResult?>> LookupByBarcodeAsync(
        string barcode,
        CancellationToken cancellationToken);
}

public sealed record ExternalProductLookupResult(
    string ProductName,
    string? Description,
    string? Uom);
