using ErrorOr;
using Sankrav.Retail.Domain.Common;

namespace Sankrav.Retail.Domain.Entities;

public sealed class ShopInvoiceFormatSettings
{
    public const string TemplateClassicA4 = "ClassicA4";
    public const string TemplateModernA4 = "ModernA4";
    public const string TemplateCompactA5 = "CompactA5";
    public const string TemplateThermalPos = "ThermalPos";

    public const string ThermalTemplateClassic80 = "ThermalClassic80";
    public const string ThermalTemplateModern80 = "ThermalModern80";
    public const string ThermalTemplateCompact58 = "ThermalCompact58";

    public const string PrintModeNormal = "Normal";
    public const string PrintModeThermal = "Thermal";

    public const string DefaultAccentColor = "#c2410c";
    public const int ThermalWidth58Mm = 58;
    public const int ThermalWidth80Mm = 80;

    public const string LogoSizeSmall = "Small";
    public const string LogoSizeMedium = "Medium";
    public const string LogoSizeLarge = "Large";

    public const string LogoAlignLeft = "Left";
    public const string LogoAlignCenter = "Center";
    public const string LogoAlignRight = "Right";

    public const int MaxShopTaglineLength = 120;
    public const int MaxUpiIdLength = 80;
    public const int MaxFooterNoteLength = 250;
    public const int MaxLogoStorageKeyLength = 120;
    public const int MaxLogoContentTypeLength = 32;

    public static readonly IReadOnlySet<string> AllowedTemplates = new HashSet<string>(StringComparer.Ordinal)
    {
        TemplateClassicA4,
        TemplateModernA4,
        TemplateCompactA5,
        TemplateThermalPos,
    };

    public static readonly IReadOnlySet<string> AllowedNormalTemplates = new HashSet<string>(StringComparer.Ordinal)
    {
        TemplateClassicA4,
        TemplateModernA4,
        TemplateCompactA5,
    };

    public static readonly IReadOnlySet<string> AllowedThermalTemplates = new HashSet<string>(StringComparer.Ordinal)
    {
        ThermalTemplateClassic80,
        ThermalTemplateModern80,
        ThermalTemplateCompact58,
    };

    public static readonly IReadOnlySet<string> AllowedPrintModes = new HashSet<string>(StringComparer.Ordinal)
    {
        PrintModeNormal,
        PrintModeThermal,
    };

    public static readonly IReadOnlySet<string> AllowedAccentColors = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "#c2410c",
        "#18181b",
        "#047857",
        "#1d4ed8",
    };

    public static readonly IReadOnlySet<string> AllowedLogoSizes = new HashSet<string>(StringComparer.Ordinal)
    {
        LogoSizeSmall,
        LogoSizeMedium,
        LogoSizeLarge,
    };

    public static readonly IReadOnlySet<string> AllowedLogoAlignments = new HashSet<string>(StringComparer.Ordinal)
    {
        LogoAlignLeft,
        LogoAlignCenter,
        LogoAlignRight,
    };

    public Guid ShopId { get; private set; }
    public int Version { get; private set; }
    public string Template { get; private set; } = TemplateClassicA4;
    public string NormalTemplate { get; private set; } = TemplateClassicA4;
    public string ThermalTemplate { get; private set; } = ThermalTemplateClassic80;
    public string DefaultPrintMode { get; private set; } = PrintModeNormal;
    public string AccentColor { get; private set; } = DefaultAccentColor;
    public int ThermalWidthMm { get; private set; } = ThermalWidth80Mm;
    public bool ShowLogo { get; private set; } = true;
    public string LogoSize { get; private set; } = LogoSizeMedium;
    public string LogoAlignment { get; private set; } = LogoAlignLeft;
    public bool ThermalMonochromeLogo { get; private set; } = true;
    public bool ShowHsnSummary { get; private set; } = true;
    public bool ShowBuyerDetails { get; private set; } = true;
    public bool ShowPaymentDetails { get; private set; } = true;
    public bool ShowSignatory { get; private set; } = true;
    public string? ShopTagline { get; private set; }
    public string? UpiId { get; private set; }
    public string? FooterNote { get; private set; }
    public string? LogoStorageKey { get; private set; }
    public string? LogoContentType { get; private set; }
    public DateTimeOffset? LogoUpdatedAt { get; private set; }
    public DateTimeOffset? UpdatedAt { get; private set; }
    public Guid? UpdatedByUserId { get; private set; }

    private ShopInvoiceFormatSettings()
    {
    }

    public static ShopInvoiceFormatSettings Create(Guid shopId) =>
        new() { ShopId = shopId };

    public bool HasLogo => !string.IsNullOrEmpty(LogoStorageKey);

    public static bool ContainsDisallowedControlCharacter(string value, bool allowNewLines = false)
    {
        ArgumentNullException.ThrowIfNull(value);

        foreach (var ch in value)
        {
            if (allowNewLines && ch is '\r' or '\n')
            {
                continue;
            }

            if (char.IsControl(ch))
            {
                return true;
            }
        }

        return false;
    }

    public ErrorOr<bool> UpdatePreferences(
        ShopInvoiceFormatUpdate update,
        Guid actor,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(update);

        var resolved = ResolveUpdate(update);
        if (resolved.IsError)
        {
            return resolved.Errors;
        }

        var next = resolved.Value;
        var unchanged =
            string.Equals(Template, next.EffectiveTemplate, StringComparison.Ordinal)
            && string.Equals(NormalTemplate, next.NormalTemplate, StringComparison.Ordinal)
            && string.Equals(ThermalTemplate, next.ThermalTemplate, StringComparison.Ordinal)
            && string.Equals(DefaultPrintMode, next.DefaultPrintMode, StringComparison.Ordinal)
            && string.Equals(AccentColor, next.AccentColor, StringComparison.Ordinal)
            && ThermalWidthMm == next.ThermalWidthMm
            && ShowLogo == update.ShowLogo
            && string.Equals(LogoSize, update.LogoSize, StringComparison.Ordinal)
            && string.Equals(LogoAlignment, update.LogoAlignment, StringComparison.Ordinal)
            && ThermalMonochromeLogo == update.ThermalMonochromeLogo
            && ShowHsnSummary == update.ShowHsnSummary
            && ShowBuyerDetails == update.ShowBuyerDetails
            && ShowPaymentDetails == update.ShowPaymentDetails
            && ShowSignatory == update.ShowSignatory
            && string.Equals(ShopTagline, next.ShopTagline, StringComparison.Ordinal)
            && string.Equals(UpiId, next.UpiId, StringComparison.Ordinal)
            && string.Equals(FooterNote, next.FooterNote, StringComparison.Ordinal);

        if (unchanged)
        {
            return false;
        }

        Template = next.EffectiveTemplate;
        NormalTemplate = next.NormalTemplate;
        ThermalTemplate = next.ThermalTemplate;
        DefaultPrintMode = next.DefaultPrintMode;
        AccentColor = next.AccentColor;
        ThermalWidthMm = next.ThermalWidthMm;
        ShowLogo = update.ShowLogo;
        LogoSize = update.LogoSize;
        LogoAlignment = update.LogoAlignment;
        ThermalMonochromeLogo = update.ThermalMonochromeLogo;
        ShowHsnSummary = update.ShowHsnSummary;
        ShowBuyerDetails = update.ShowBuyerDetails;
        ShowPaymentDetails = update.ShowPaymentDetails;
        ShowSignatory = update.ShowSignatory;
        ShopTagline = next.ShopTagline;
        UpiId = next.UpiId;
        FooterNote = next.FooterNote;
        MarkUpdated(actor, now);
        return true;
    }

    public string? SetLogo(string storageKey, string contentType, Guid actor, DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(storageKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);

        var previousKey = LogoStorageKey;
        LogoStorageKey = storageKey;
        LogoContentType = contentType;
        LogoUpdatedAt = now;
        ShowLogo = true;
        MarkUpdated(actor, now);
        return previousKey;
    }

    public string? ClearLogo(Guid actor, DateTimeOffset now)
    {
        if (LogoStorageKey is null)
        {
            return null;
        }

        var previousKey = LogoStorageKey;
        LogoStorageKey = null;
        LogoContentType = null;
        LogoUpdatedAt = null;
        MarkUpdated(actor, now);
        return previousKey;
    }

    private ErrorOr<ResolvedUpdate> ResolveUpdate(ShopInvoiceFormatUpdate update)
    {
        var baseValidation = ValidateCommonFields(update);
        if (baseValidation.IsError)
        {
            return baseValidation.Errors;
        }

        var normalTemplate = string.IsNullOrWhiteSpace(update.NormalTemplate)
            ? (AllowedNormalTemplates.Contains(update.Template) ? update.Template : NormalTemplate)
            : update.NormalTemplate;
        if (!AllowedNormalTemplates.Contains(normalTemplate))
        {
            return Errors.InvoiceFormatSettings.NormalTemplateInvalid;
        }

        var thermalTemplate = string.IsNullOrWhiteSpace(update.ThermalTemplate)
            ? (update.ThermalWidthMm == ThermalWidth58Mm ? ThermalTemplateCompact58 : ThermalTemplate)
            : update.ThermalTemplate;
        if (!AllowedThermalTemplates.Contains(thermalTemplate))
        {
            return Errors.InvoiceFormatSettings.ThermalTemplateInvalid;
        }

        var printMode = string.IsNullOrWhiteSpace(update.DefaultPrintMode)
            ? (string.Equals(update.Template, TemplateThermalPos, StringComparison.Ordinal)
                ? PrintModeThermal
                : PrintModeNormal)
            : update.DefaultPrintMode;
        if (!AllowedPrintModes.Contains(printMode))
        {
            return Errors.InvoiceFormatSettings.DefaultPrintModeInvalid;
        }

        var effectiveTemplate = string.Equals(printMode, PrintModeThermal, StringComparison.Ordinal)
            ? TemplateThermalPos
            : normalTemplate;
        var resolvedThermalWidth = string.Equals(thermalTemplate, ThermalTemplateCompact58, StringComparison.Ordinal)
            ? ThermalWidth58Mm
            : ThermalWidth80Mm;

        return new ResolvedUpdate(
            effectiveTemplate,
            normalTemplate,
            thermalTemplate,
            printMode,
            update.AccentColor.Trim().ToLowerInvariant(),
            resolvedThermalWidth,
            NormalizeOptional(update.ShopTagline),
            NormalizeOptional(update.UpiId),
            NormalizeOptional(update.FooterNote));
    }

    private static ErrorOr<Success> ValidateCommonFields(ShopInvoiceFormatUpdate update)
    {
        if (!AllowedTemplates.Contains(update.Template))
        {
            return Errors.InvoiceFormatSettings.TemplateInvalid;
        }

        if (string.IsNullOrWhiteSpace(update.AccentColor) || !AllowedAccentColors.Contains(update.AccentColor.Trim()))
        {
            return Errors.InvoiceFormatSettings.AccentColorInvalid;
        }

        if (update.ThermalWidthMm is not (ThermalWidth58Mm or ThermalWidth80Mm))
        {
            return Errors.InvoiceFormatSettings.ThermalWidthInvalid;
        }

        if (!AllowedLogoSizes.Contains(update.LogoSize))
        {
            return Errors.InvoiceFormatSettings.LogoSizeInvalid;
        }

        if (!AllowedLogoAlignments.Contains(update.LogoAlignment))
        {
            return Errors.InvoiceFormatSettings.LogoAlignmentInvalid;
        }

        return ValidateOptionalStrings(update);
    }

    private static ErrorOr<Success> ValidateOptionalStrings(ShopInvoiceFormatUpdate update)
    {
        if (update.ShopTagline is not null)
        {
            if (ContainsDisallowedControlCharacter(update.ShopTagline))
            {
                return Errors.InvoiceFormatSettings.ShopTaglineInvalid;
            }

            if (update.ShopTagline.Trim().Length > MaxShopTaglineLength)
            {
                return Errors.InvoiceFormatSettings.ShopTaglineTooLong;
            }
        }

        if (update.UpiId is not null)
        {
            var trimmedUpi = update.UpiId.Trim();
            if (trimmedUpi.Length > MaxUpiIdLength
                || ContainsDisallowedControlCharacter(update.UpiId)
                || trimmedUpi.Any(char.IsWhiteSpace))
            {
                return Errors.InvoiceFormatSettings.UpiIdInvalid;
            }
        }

        if (update.FooterNote is not null)
        {
            if (ContainsDisallowedControlCharacter(update.FooterNote, allowNewLines: true))
            {
                return Errors.InvoiceFormatSettings.FooterNoteInvalid;
            }

            if (update.FooterNote.Trim().Length > MaxFooterNoteLength)
            {
                return Errors.InvoiceFormatSettings.FooterNoteTooLong;
            }
        }

        return Result.Success;
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void MarkUpdated(Guid actor, DateTimeOffset now)
    {
        Version++;
        UpdatedAt = now;
        UpdatedByUserId = actor;
    }

    private sealed record ResolvedUpdate(
        string EffectiveTemplate,
        string NormalTemplate,
        string ThermalTemplate,
        string DefaultPrintMode,
        string AccentColor,
        int ThermalWidthMm,
        string? ShopTagline,
        string? UpiId,
        string? FooterNote);
}

public sealed record ShopInvoiceFormatUpdate(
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
    string? NormalTemplate = null,
    string? ThermalTemplate = null,
    string? DefaultPrintMode = null);
