using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Infrastructure.Data.Configurations;

internal sealed class ShopInvoiceFormatSettingsConfiguration : IEntityTypeConfiguration<ShopInvoiceFormatSettings>
{
    public void Configure(EntityTypeBuilder<ShopInvoiceFormatSettings> builder)
    {
        builder.ToTable("shop_invoice_format_settings", table =>
        {
            table.HasCheckConstraint("ck_shop_invoice_format_settings_version", "version >= 0");
            table.HasCheckConstraint(
                "ck_shop_invoice_format_settings_template",
                "template IN ('ClassicA4', 'ModernA4', 'CompactA5', 'ThermalPos')");
            table.HasCheckConstraint(
                "ck_shop_invoice_format_settings_normal_template",
                "normal_template IN ('ClassicA4', 'ModernA4', 'CompactA5')");
            table.HasCheckConstraint(
                "ck_shop_invoice_format_settings_thermal_template",
                "thermal_template IN ('ThermalClassic80', 'ThermalModern80', 'ThermalCompact58')");
            table.HasCheckConstraint(
                "ck_shop_invoice_format_settings_default_print_mode",
                "default_print_mode IN ('Normal', 'Thermal')");
            table.HasCheckConstraint(
                "ck_shop_invoice_format_settings_thermal_width",
                "thermal_width_mm IN (58, 80)");
            table.HasCheckConstraint(
                "ck_shop_invoice_format_settings_logo_size",
                "logo_size IN ('Small', 'Medium', 'Large')");
            table.HasCheckConstraint(
                "ck_shop_invoice_format_settings_logo_alignment",
                "logo_alignment IN ('Left', 'Center', 'Right')");
            table.HasCheckConstraint(
                "ck_shop_invoice_format_settings_logo_pair",
                "(logo_storage_key IS NULL) = (logo_content_type IS NULL)");
            table.HasCheckConstraint(
                "ck_shop_invoice_format_settings_audit",
                "(updated_at IS NULL) = (updated_by_user_id IS NULL)");
        });

        builder.HasKey(settings => settings.ShopId);
        ConfigureProperties(builder);

        builder.HasOne<Shop>()
            .WithMany()
            .HasForeignKey(settings => settings.ShopId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ShopMembership>()
            .WithMany()
            .HasPrincipalKey(membership => new { membership.ShopId, membership.UserId })
            .HasForeignKey(settings => new { settings.ShopId, UserId = settings.UpdatedByUserId })
            .OnDelete(DeleteBehavior.Restrict);
    }

    private static void ConfigureProperties(EntityTypeBuilder<ShopInvoiceFormatSettings> builder)
    {
        builder.Property(settings => settings.Version).IsConcurrencyToken();
        builder.Property(settings => settings.Template)
            .HasMaxLength(24)
            .HasDefaultValue(ShopInvoiceFormatSettings.TemplateClassicA4);
        builder.Property(settings => settings.NormalTemplate)
            .HasMaxLength(24)
            .HasDefaultValue(ShopInvoiceFormatSettings.TemplateClassicA4);
        builder.Property(settings => settings.ThermalTemplate)
            .HasMaxLength(24)
            .HasDefaultValue(ShopInvoiceFormatSettings.ThermalTemplateClassic80);
        builder.Property(settings => settings.DefaultPrintMode)
            .HasMaxLength(16)
            .HasDefaultValue(ShopInvoiceFormatSettings.PrintModeNormal);
        builder.Property(settings => settings.AccentColor)
            .HasMaxLength(16)
            .HasDefaultValue(ShopInvoiceFormatSettings.DefaultAccentColor);
        builder.Property(settings => settings.ThermalWidthMm)
            .HasDefaultValue(ShopInvoiceFormatSettings.ThermalWidth80Mm);
        builder.Property(settings => settings.ShowLogo).HasDefaultValue(true);
        builder.Property(settings => settings.LogoSize)
            .HasMaxLength(12)
            .HasDefaultValue(ShopInvoiceFormatSettings.LogoSizeMedium);
        builder.Property(settings => settings.LogoAlignment)
            .HasMaxLength(12)
            .HasDefaultValue(ShopInvoiceFormatSettings.LogoAlignLeft);
        builder.Property(settings => settings.ThermalMonochromeLogo).HasDefaultValue(true);
        builder.Property(settings => settings.ShowHsnSummary).HasDefaultValue(true);
        builder.Property(settings => settings.ShowBuyerDetails).HasDefaultValue(true);
        builder.Property(settings => settings.ShowPaymentDetails).HasDefaultValue(true);
        builder.Property(settings => settings.ShowSignatory).HasDefaultValue(true);
        builder.Property(settings => settings.ShopTagline)
            .HasMaxLength(ShopInvoiceFormatSettings.MaxShopTaglineLength);
        builder.Property(settings => settings.UpiId)
            .HasMaxLength(ShopInvoiceFormatSettings.MaxUpiIdLength);
        builder.Property(settings => settings.FooterNote)
            .HasMaxLength(ShopInvoiceFormatSettings.MaxFooterNoteLength);
        builder.Property(settings => settings.LogoStorageKey)
            .HasMaxLength(ShopInvoiceFormatSettings.MaxLogoStorageKeyLength);
        builder.Property(settings => settings.LogoContentType)
            .HasMaxLength(ShopInvoiceFormatSettings.MaxLogoContentTypeLength);
    }
}
