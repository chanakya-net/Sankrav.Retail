using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sankrav.Retail.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261214171936_AddDualInvoiceFormatPreferences : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "default_print_mode",
            table: "shop_invoice_format_settings",
            type: "character varying(16)",
            maxLength: 16,
            nullable: false,
            defaultValue: "Normal");

        migrationBuilder.AddColumn<string>(
            name: "normal_template",
            table: "shop_invoice_format_settings",
            type: "character varying(24)",
            maxLength: 24,
            nullable: false,
            defaultValue: "ClassicA4");

        migrationBuilder.AddColumn<string>(
            name: "thermal_template",
            table: "shop_invoice_format_settings",
            type: "character varying(24)",
            maxLength: 24,
            nullable: false,
            defaultValue: "ThermalClassic80");

        migrationBuilder.AddCheckConstraint(
            name: "ck_shop_invoice_format_settings_default_print_mode",
            table: "shop_invoice_format_settings",
            sql: "default_print_mode IN ('Normal', 'Thermal')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_shop_invoice_format_settings_normal_template",
            table: "shop_invoice_format_settings",
            sql: "normal_template IN ('ClassicA4', 'ModernA4', 'CompactA5')");

        migrationBuilder.AddCheckConstraint(
            name: "ck_shop_invoice_format_settings_thermal_template",
            table: "shop_invoice_format_settings",
            sql: "thermal_template IN ('ThermalClassic80', 'ThermalModern80', 'ThermalCompact58')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "ck_shop_invoice_format_settings_default_print_mode",
            table: "shop_invoice_format_settings");

        migrationBuilder.DropCheckConstraint(
            name: "ck_shop_invoice_format_settings_normal_template",
            table: "shop_invoice_format_settings");

        migrationBuilder.DropCheckConstraint(
            name: "ck_shop_invoice_format_settings_thermal_template",
            table: "shop_invoice_format_settings");

        migrationBuilder.DropColumn(
            name: "default_print_mode",
            table: "shop_invoice_format_settings");

        migrationBuilder.DropColumn(
            name: "normal_template",
            table: "shop_invoice_format_settings");

        migrationBuilder.DropColumn(
            name: "thermal_template",
            table: "shop_invoice_format_settings");
    }
}
