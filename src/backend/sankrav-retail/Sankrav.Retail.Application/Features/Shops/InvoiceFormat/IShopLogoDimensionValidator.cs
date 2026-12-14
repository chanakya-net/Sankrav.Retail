using ErrorOr;

namespace Sankrav.Retail.Application.Features.Shops.InvoiceFormat;

public interface IShopLogoDimensionValidator
{
    ErrorOr<Success> ValidateDimensions(byte[] content);
}
