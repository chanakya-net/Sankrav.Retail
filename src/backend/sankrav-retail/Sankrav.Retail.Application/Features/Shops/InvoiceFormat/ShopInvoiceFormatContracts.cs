using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Common.Storage;
using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Application.Features.Shops.InvoiceFormat;

public sealed record ShopInvoiceFormatSettingsDto(
    Guid ShopId,
    int Version,
    string Template,
    string NormalTemplate,
    string ThermalTemplate,
    string DefaultPrintMode,
    string AccentColor,
    int ThermalWidthMm,
    bool ShowLogo,
    string LogoSize,
    string LogoAlignment,
    bool ThermalMonochromeLogo,
    bool ShowHsnSummary,
    bool ShowBuyerDetails,
    bool ShowPaymentDetails,
    bool ShowSignatory,
    string? ShopTagline,
    string? UpiId,
    string? FooterNote,
    bool HasLogo,
    DateTimeOffset? LogoUpdatedAt,
    DateTimeOffset? UpdatedAt)
{
    public static ShopInvoiceFormatSettingsDto From(Guid shopId, ShopInvoiceFormatSettings? saved)
    {
        var current = saved ?? ShopInvoiceFormatSettings.Create(shopId);
        return new ShopInvoiceFormatSettingsDto(
            shopId,
            current.Version,
            current.Template,
            current.NormalTemplate,
            current.ThermalTemplate,
            current.DefaultPrintMode,
            current.AccentColor,
            current.ThermalWidthMm,
            current.ShowLogo,
            current.LogoSize,
            current.LogoAlignment,
            current.ThermalMonochromeLogo,
            current.ShowHsnSummary,
            current.ShowBuyerDetails,
            current.ShowPaymentDetails,
            current.ShowSignatory,
            current.ShopTagline,
            current.UpiId,
            current.FooterNote,
            current.HasLogo,
            current.LogoUpdatedAt,
            current.UpdatedAt);
    }
}

public sealed record GetShopInvoiceFormatQuery(
    Guid ShopId,
    Guid ActorUserId,
    SessionClaims? Session = null);

public sealed record UpdateShopInvoiceFormatCommand(
    Guid ShopId,
    Guid ActorUserId,
    string Template,
    string AccentColor,
    int ThermalWidthMm,
    bool ShowLogo,
    string LogoSize,
    string LogoAlignment,
    bool ThermalMonochromeLogo,
    bool ShowHsnSummary,
    bool ShowBuyerDetails,
    bool ShowPaymentDetails,
    bool ShowSignatory,
    string? ShopTagline,
    string? UpiId,
    string? FooterNote,
    int ExpectedVersion,
    string? NormalTemplate = null,
    string? ThermalTemplate = null,
    string? DefaultPrintMode = null)
{
    public SessionClaims? Session { get; init; }
}

public sealed record GetShopLogoQuery(
    Guid ShopId,
    Guid ActorUserId,
    SessionClaims? Session = null,
    string? IfNoneMatch = null);

public sealed record UploadShopLogoCommand(
    Guid ShopId,
    Guid ActorUserId,
    byte[] Content,
    string? DeclaredContentType,
    int? ExpectedVersion)
{
    public SessionClaims? Session { get; init; }
}

public sealed record RemoveShopLogoCommand(
    Guid ShopId,
    Guid ActorUserId,
    int? ExpectedVersion)
{
    public SessionClaims? Session { get; init; }
}

public sealed record ShopLogoFileResult(
    TenantFileReadResult? File,
    string ContentType,
    string ETag,
    bool NotModified = false);
