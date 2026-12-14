using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Shops.InvoiceFormat;
using SkiaSharp;

namespace Sankrav.Retail.Infrastructure.Services.Storage;

public sealed class SkiaShopLogoDimensionValidator : IShopLogoDimensionValidator
{
    public const int MaxWidthPx = 512;
    public const int MaxHeightPx = 256;

    public ErrorOr<Success> ValidateDimensions(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);

        using var inputStream = new MemoryStream(content, writable: false);
        using var codec = SKCodec.Create(inputStream);
        if (codec is null)
        {
            return Errors.InvoiceFormatSettings.LogoUnsupportedFormat;
        }

        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0)
        {
            return Errors.InvoiceFormatSettings.LogoUnsupportedFormat;
        }

        if (info.Width > MaxWidthPx || info.Height > MaxHeightPx)
        {
            return Errors.InvoiceFormatSettings.LogoDimensionsTooLarge;
        }

        return Result.Success;
    }
}
