using ErrorOr;

namespace Sankrav.Retail.Application.Features.Shops.InvoiceFormat;

public sealed record ProcessedShopLogo(byte[] Content, string ContentType);

public interface IShopLogoProcessor
{
    Task<ErrorOr<ProcessedShopLogo>> ProcessAsync(
        byte[] content,
        string validatedContentType,
        CancellationToken ct = default);
}
