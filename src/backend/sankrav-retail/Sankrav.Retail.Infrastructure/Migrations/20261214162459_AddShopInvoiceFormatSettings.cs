using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sankrav.Retail.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261214162459_AddShopInvoiceFormatSettings : Migration
{
    private static readonly string[] MembershipPrincipalColumns = ["shop_id", "user_id"];
    private static readonly string[] UpdatedByIndexColumns = ["shop_id", "updated_by_user_id"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "shop_invoice_format_settings",
            columns: table => new
            {
                shop_id = table.Column<Guid>(type: "uuid", nullable: false),
                version = table.Column<int>(type: "integer", nullable: false),
                template = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false, defaultValue: "ClassicA4"),
                normal_template = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false, defaultValue: "ClassicA4"),
                thermal_template = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false, defaultValue: "ThermalClassic80"),
                default_print_mode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, defaultValue: "Normal"),
                accent_color = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false, defaultValue: "#c2410c"),
                thermal_width_mm = table.Column<int>(type: "integer", nullable: false, defaultValue: 80),
                show_logo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                logo_size = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false, defaultValue: "Medium"),
                logo_alignment = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false, defaultValue: "Left"),
                thermal_monochrome_logo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                show_hsn_summary = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                show_buyer_details = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                show_payment_details = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                show_signatory = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                shop_tagline = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                upi_id = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                footer_note = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: true),
                logo_storage_key = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                logo_content_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                logo_updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                updated_by_user_id = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_shop_invoice_format_settings", x => x.shop_id);
                table.CheckConstraint("ck_shop_invoice_format_settings_audit", "(updated_at IS NULL) = (updated_by_user_id IS NULL)");
                table.CheckConstraint("ck_shop_invoice_format_settings_default_print_mode", "default_print_mode IN ('Normal', 'Thermal')");
                table.CheckConstraint("ck_shop_invoice_format_settings_logo_alignment", "logo_alignment IN ('Left', 'Center', 'Right')");
                table.CheckConstraint("ck_shop_invoice_format_settings_logo_pair", "(logo_storage_key IS NULL) = (logo_content_type IS NULL)");
                table.CheckConstraint("ck_shop_invoice_format_settings_logo_size", "logo_size IN ('Small', 'Medium', 'Large')");
                table.CheckConstraint("ck_shop_invoice_format_settings_normal_template", "normal_template IN ('ClassicA4', 'ModernA4', 'CompactA5')");
                table.CheckConstraint("ck_shop_invoice_format_settings_template", "template IN ('ClassicA4', 'ModernA4', 'CompactA5', 'ThermalPos')");
                table.CheckConstraint("ck_shop_invoice_format_settings_thermal_template", "thermal_template IN ('ThermalClassic80', 'ThermalModern80', 'ThermalCompact58')");
                table.CheckConstraint("ck_shop_invoice_format_settings_thermal_width", "thermal_width_mm IN (58, 80)");
                table.CheckConstraint("ck_shop_invoice_format_settings_version", "version >= 0");
                table.ForeignKey(
                    name: "fk_shop_invoice_format_settings_shop_memberships_shop_id_updat",
                    columns: x => new { x.shop_id, x.updated_by_user_id },
                    principalTable: "shop_memberships",
                    principalColumns: MembershipPrincipalColumns,
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "fk_shop_invoice_format_settings_shops_shop_id",
                    column: x => x.shop_id,
                    principalTable: "shops",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_shop_invoice_format_settings_shop_id_updated_by_user_id",
            table: "shop_invoice_format_settings",
            columns: UpdatedByIndexColumns);

        migrationBuilder.Sql("""
            ALTER TABLE public.shop_invoice_format_settings ENABLE ROW LEVEL SECURITY;
            ALTER TABLE public.shop_invoice_format_settings FORCE ROW LEVEL SECURITY;
            CREATE POLICY shop_invoice_format_settings_shop_isolation ON public.shop_invoice_format_settings
                USING (shop_id = nullif(current_setting('app.active_shop_id', true), '')::uuid)
                WITH CHECK (shop_id = nullif(current_setting('app.active_shop_id', true), '')::uuid);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            "DROP POLICY IF EXISTS shop_invoice_format_settings_shop_isolation ON public.shop_invoice_format_settings;");

        migrationBuilder.DropTable(
            name: "shop_invoice_format_settings");
    }
}
