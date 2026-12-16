using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sankrav.Retail.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261216073105_UserScopedTillSessions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_tills_shop_id_normalized_name",
            table: "tills");

        migrationBuilder.AddColumn<Guid>(
            name: "owner_user_id",
            table: "tills",
            type: "uuid",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_tills_shop_id_normalized_name",
            table: "tills",
            columns: new[] { "shop_id", "normalized_name" },
            unique: true,
            filter: "owner_user_id IS NULL");

        migrationBuilder.CreateIndex(
            name: "ix_tills_shop_id_owner_user_id",
            table: "tills",
            columns: new[] { "shop_id", "owner_user_id" },
            unique: true,
            filter: "owner_user_id IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "ix_till_sessions_shop_id_cashier_id",
            table: "till_sessions",
            columns: new[] { "shop_id", "cashier_id" },
            unique: true,
            filter: "state = 1");

        migrationBuilder.AddForeignKey(
            name: "fk_tills_shop_memberships_shop_id_owner_user_id",
            table: "tills",
            columns: new[] { "shop_id", "owner_user_id" },
            principalTable: "shop_memberships",
            principalColumns: new[] { "shop_id", "user_id" },
            onDelete: ReferentialAction.Restrict);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "fk_tills_shop_memberships_shop_id_owner_user_id",
            table: "tills");

        migrationBuilder.DropIndex(
            name: "ix_tills_shop_id_normalized_name",
            table: "tills");

        migrationBuilder.DropIndex(
            name: "ix_tills_shop_id_owner_user_id",
            table: "tills");

        migrationBuilder.DropIndex(
            name: "ix_till_sessions_shop_id_cashier_id",
            table: "till_sessions");

        migrationBuilder.DropColumn(
            name: "owner_user_id",
            table: "tills");

        migrationBuilder.CreateIndex(
            name: "ix_tills_shop_id_normalized_name",
            table: "tills",
            columns: new[] { "shop_id", "normalized_name" },
            unique: true);
    }
}
