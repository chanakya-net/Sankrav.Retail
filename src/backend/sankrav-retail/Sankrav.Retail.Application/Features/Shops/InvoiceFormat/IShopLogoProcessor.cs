using ErrorOr;

namespace Sankrav.Retail.Application.Features.Shops.InvoiceFormat;

public sealed record ProcessedShopLogo(byte[] Content, string ContentType);

public interface IShopLogoProcessor
{
    ErrorOr<ProcessedShopLogo> Process(byte[] content, string validatedContentType);
}
