using ErrorOr;

namespace Sankrav.Retail.Domain.Common;

public static partial class Errors
{
    public static class InvoiceFormatSettings
    {
        public static Error TemplateInvalid => Error.Validation(
            code: "InvoiceFormatSettings.TemplateInvalid",
            description: "Invoice template must be ClassicA4, ModernA4, CompactA5, or ThermalPos.");

        public static Error NormalTemplateInvalid => Error.Validation(
            code: "InvoiceFormatSettings.NormalTemplateInvalid",
            description: "Normal invoice format must be ClassicA4, ModernA4, or CompactA5.");

        public static Error ThermalTemplateInvalid => Error.Validation(
            code: "InvoiceFormatSettings.ThermalTemplateInvalid",
            description: "Thermal receipt format must be ThermalClassic80, ThermalModern80, or ThermalCompact58.");

        public static Error DefaultPrintModeInvalid => Error.Validation(
            code: "InvoiceFormatSettings.DefaultPrintModeInvalid",
            description: "Default print mode must be Normal or Thermal.");

        public static Error AccentColorInvalid => Error.Validation(
            code: "InvoiceFormatSettings.AccentColorInvalid",
            description: "Accent color must be one of the supported palette tones.");

        public static Error ThermalWidthInvalid => Error.Validation(
            code: "InvoiceFormatSettings.ThermalWidthInvalid",
            description: "Thermal paper width must be 58 mm or 80 mm.");

        public static Error LogoSizeInvalid => Error.Validation(
            code: "InvoiceFormatSettings.LogoSizeInvalid",
            description: "Logo size must be Small, Medium, or Large.");

        public static Error LogoAlignmentInvalid => Error.Validation(
            code: "InvoiceFormatSettings.LogoAlignmentInvalid",
            description: "Logo alignment must be Left, Center, or Right.");

        public static Error ShopTaglineInvalid => Error.Validation(
            code: "InvoiceFormatSettings.ShopTaglineInvalid",
            description: "Shop tagline contains unsupported control characters.");

        public static Error ShopTaglineTooLong => Error.Validation(
            code: "InvoiceFormatSettings.ShopTaglineTooLong",
            description: "Shop tagline cannot exceed 120 characters.");

        public static Error UpiIdInvalid => Error.Validation(
            code: "InvoiceFormatSettings.UpiIdInvalid",
            description: "UPI ID contains invalid characters or exceeds 80 characters.");

        public static Error FooterNoteInvalid => Error.Validation(
            code: "InvoiceFormatSettings.FooterNoteInvalid",
            description: "Footer note contains unsupported control characters.");

        public static Error FooterNoteTooLong => Error.Validation(
            code: "InvoiceFormatSettings.FooterNoteTooLong",
            description: "Footer note cannot exceed 250 characters.");

        public static Error VersionConflict => Error.Conflict(
            code: "InvoiceFormatSettings.VersionConflict",
            description: "Invoice format settings were changed elsewhere. Reload and try again.");
    }
}
