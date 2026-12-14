using ErrorOr;
using DomainErrors = Sankrav.Retail.Domain.Common.Errors;

namespace Sankrav.Retail.Application.Common.Errors;

public static partial class Errors
{
    public static class InvoiceFormatSettings
    {
        public static Error TemplateInvalid => DomainErrors.InvoiceFormatSettings.TemplateInvalid;
        public static Error NormalTemplateInvalid => DomainErrors.InvoiceFormatSettings.NormalTemplateInvalid;
        public static Error ThermalTemplateInvalid => DomainErrors.InvoiceFormatSettings.ThermalTemplateInvalid;
        public static Error DefaultPrintModeInvalid => DomainErrors.InvoiceFormatSettings.DefaultPrintModeInvalid;
        public static Error AccentColorInvalid => DomainErrors.InvoiceFormatSettings.AccentColorInvalid;
        public static Error ThermalWidthInvalid => DomainErrors.InvoiceFormatSettings.ThermalWidthInvalid;
        public static Error LogoSizeInvalid => DomainErrors.InvoiceFormatSettings.LogoSizeInvalid;
        public static Error LogoAlignmentInvalid => DomainErrors.InvoiceFormatSettings.LogoAlignmentInvalid;
        public static Error ShopTaglineInvalid => DomainErrors.InvoiceFormatSettings.ShopTaglineInvalid;
        public static Error ShopTaglineTooLong => DomainErrors.InvoiceFormatSettings.ShopTaglineTooLong;
        public static Error UpiIdInvalid => DomainErrors.InvoiceFormatSettings.UpiIdInvalid;
        public static Error FooterNoteInvalid => DomainErrors.InvoiceFormatSettings.FooterNoteInvalid;
        public static Error FooterNoteTooLong => DomainErrors.InvoiceFormatSettings.FooterNoteTooLong;
        public static Error VersionConflict => DomainErrors.InvoiceFormatSettings.VersionConflict;

        public static Error LogoRequired => Error.Validation(
            code: "InvoiceFormatSettings.LogoRequired",
            description: "Select a shop logo image to upload.");

        public static Error LogoTooLarge => Error.Validation(
            code: "InvoiceFormatSettings.LogoTooLarge",
            description: "Shop logo image cannot exceed 190 KB.");

        public static Error LogoDimensionsTooLarge => Error.Validation(
            code: "InvoiceFormatSettings.LogoDimensionsTooLarge",
            description: "Shop logo image cannot exceed 512x256 pixels.");

        public static Error LogoUnsupportedFormat => Error.Validation(
            code: "InvoiceFormatSettings.LogoUnsupportedFormat",
            description: "Shop logo must be a valid PNG, JPEG, or WebP image.");

        public static Error LogoNotFound => Error.NotFound(
            code: "InvoiceFormatSettings.LogoNotFound",
            description: "This shop does not have a logo uploaded.");
    }
}
