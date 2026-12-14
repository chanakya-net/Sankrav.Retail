using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Domain.Unit.Tests.Entities;

public class ShopInvoiceFormatSettingsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 14, 16, 0, 0, TimeSpan.Zero);

    private static ShopInvoiceFormatUpdate ValidUpdate(
        string template = ShopInvoiceFormatSettings.TemplateModernA4,
        int thermalWidthMm = 80) =>
        new(
            template,
            AccentColor: "#047857",
            thermalWidthMm,
            ShowLogo: true,
            LogoSize: ShopInvoiceFormatSettings.LogoSizeMedium,
            LogoAlignment: ShopInvoiceFormatSettings.LogoAlignCenter,
            ThermalMonochromeLogo: true,
            ShowHsnSummary: true,
            ShowBuyerDetails: true,
            ShowPaymentDetails: true,
            ShowSignatory: true,
            ShopTagline: "Fresh retail store",
            UpiId: "shop@upi",
            FooterNote: "Thank you for visiting.");

    [Fact]
    public void Create_SetsDefaultClassicA4WithNoLogo()
    {
        var shopId = Guid.NewGuid();
        var settings = ShopInvoiceFormatSettings.Create(shopId);

        Assert.Equal(shopId, settings.ShopId);
        Assert.Equal(0, settings.Version);
        Assert.Equal(ShopInvoiceFormatSettings.TemplateClassicA4, settings.Template);
        Assert.Equal(ShopInvoiceFormatSettings.DefaultAccentColor, settings.AccentColor);
        Assert.Equal(80, settings.ThermalWidthMm);
        Assert.False(settings.HasLogo);
        Assert.Null(settings.LogoStorageKey);
        Assert.Null(settings.LogoContentType);
    }

    [Fact]
    public void UpdatePreferences_AppliesValidChangesAndIncrementsVersion()
    {
        var settings = ShopInvoiceFormatSettings.Create(Guid.NewGuid());
        var actor = Guid.NewGuid();

        var result = settings.UpdatePreferences(ValidUpdate(), actor, Now);

        Assert.False(result.IsError);
        Assert.True(result.Value);
        Assert.Equal(1, settings.Version);
        Assert.Equal(ShopInvoiceFormatSettings.TemplateModernA4, settings.Template);
        Assert.Equal("#047857", settings.AccentColor);
        Assert.Equal(ShopInvoiceFormatSettings.LogoAlignCenter, settings.LogoAlignment);
        Assert.Equal("Fresh retail store", settings.ShopTagline);
        Assert.Equal("shop@upi", settings.UpiId);
        Assert.Equal(Now, settings.UpdatedAt);
        Assert.Equal(actor, settings.UpdatedByUserId);
    }

    [Fact]
    public void UpdatePreferences_WhenUnchanged_ReturnsFalseWithoutBumpingVersion()
    {
        var settings = ShopInvoiceFormatSettings.Create(Guid.NewGuid());
        var actor = Guid.NewGuid();
        var update = ValidUpdate();

        settings.UpdatePreferences(update, actor, Now);
        var repeat = settings.UpdatePreferences(update, actor, Now.AddMinutes(5));

        Assert.False(repeat.IsError);
        Assert.False(repeat.Value);
        Assert.Equal(1, settings.Version);
    }

    [Theory]
    [InlineData("UnknownFormat")]
    [InlineData("")]
    public void UpdatePreferences_RejectsUnsupportedTemplate(string template)
    {
        var settings = ShopInvoiceFormatSettings.Create(Guid.NewGuid());

        var result = settings.UpdatePreferences(ValidUpdate(template: template), Guid.NewGuid(), Now);

        Assert.True(result.IsError);
        Assert.Equal(Errors.InvoiceFormatSettings.TemplateInvalid.Code, result.FirstError.Code);
    }

    [Fact]
    public void UpdatePreferences_RejectsInvalidThermalWidth()
    {
        var settings = ShopInvoiceFormatSettings.Create(Guid.NewGuid());

        var result = settings.UpdatePreferences(ValidUpdate(thermalWidthMm: 72), Guid.NewGuid(), Now);

        Assert.True(result.IsError);
        Assert.Equal(Errors.InvoiceFormatSettings.ThermalWidthInvalid.Code, result.FirstError.Code);
    }

    [Fact]
    public void SetAndClearLogo_TracksPreviousStorageKeyAndHasLogoState()
    {
        var shopId = Guid.NewGuid();
        var settings = ShopInvoiceFormatSettings.Create(shopId);
        var actor = Guid.NewGuid();

        var prev1 = settings.SetLogo($"shop-logos/{shopId:N}/{Guid.NewGuid():N}", "image/png", actor, Now);
        Assert.Null(prev1);
        Assert.True(settings.HasLogo);
        Assert.Equal(1, settings.Version);

        var secondKey = $"shop-logos/{shopId:N}/{Guid.NewGuid():N}";
        var firstKey = settings.LogoStorageKey;
        var prev2 = settings.SetLogo(secondKey, "image/webp", actor, Now.AddMinutes(1));
        Assert.Equal(firstKey, prev2);
        Assert.Equal(secondKey, settings.LogoStorageKey);
        Assert.Equal(2, settings.Version);

        var cleared = settings.ClearLogo(actor, Now.AddMinutes(2));
        Assert.Equal(secondKey, cleared);
        Assert.False(settings.HasLogo);
        Assert.Null(settings.LogoStorageKey);
        Assert.Null(settings.LogoContentType);
        Assert.Equal(3, settings.Version);
    }
}
