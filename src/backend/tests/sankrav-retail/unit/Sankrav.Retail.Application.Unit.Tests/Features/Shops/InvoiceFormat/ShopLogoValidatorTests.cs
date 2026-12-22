using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Shops.InvoiceFormat;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Shops.InvoiceFormat;

public class ShopLogoValidatorTests
{
    private static readonly byte[] ValidPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];
    private static readonly byte[] ValidJpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];
    private static readonly byte[] ValidWebP = [0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50];

    [Fact]
    public void Validate_AcceptsPngJpegAndWebPByMagicBytes()
    {
        var png = ShopLogoValidator.Validate(ValidPng, "image/png");
        var jpeg = ShopLogoValidator.Validate(ValidJpeg, "image/jpeg");
        var webp = ShopLogoValidator.Validate(ValidWebP, "image/webp");

        Assert.False(png.IsError);
        Assert.Equal("image/png", png.Value);
        Assert.False(jpeg.IsError);
        Assert.Equal("image/jpeg", jpeg.Value);
        Assert.False(webp.IsError);
        Assert.Equal("image/webp", webp.Value);
    }

    [Fact]
    public void Validate_RejectsSvgAndMismatchedDeclaredType()
    {
        var svgBytes = "<svg xmlns='http://www.w3.org/2000/svg'><script>alert(1)</script></svg>"u8.ToArray();

        var svgResult = ShopLogoValidator.Validate(svgBytes, "image/svg+xml");
        var spoofedResult = ShopLogoValidator.Validate(ValidPng, "image/jpeg");

        Assert.True(svgResult.IsError);
        Assert.Equal(Errors.InvoiceFormatSettings.LogoUnsupportedFormat.Code, svgResult.FirstError.Code);
        Assert.True(spoofedResult.IsError);
        Assert.Equal(Errors.InvoiceFormatSettings.LogoUnsupportedFormat.Code, spoofedResult.FirstError.Code);
    }

    [Fact]
    public void Validate_RejectsEmptyOrOversizedLogo()
    {
        var empty = ShopLogoValidator.Validate([], "image/png");
        var oversized = new byte[ShopLogoValidator.MaxLogoSizeBytes + 1];
        ValidPng.CopyTo(oversized, 0);
        var tooBig = ShopLogoValidator.Validate(oversized, "image/png");

        Assert.True(empty.IsError);
        Assert.Equal(Errors.InvoiceFormatSettings.LogoRequired.Code, empty.FirstError.Code);
        Assert.True(tooBig.IsError);
        Assert.Equal(Errors.InvoiceFormatSettings.LogoTooLarge.Code, tooBig.FirstError.Code);
    }
}
