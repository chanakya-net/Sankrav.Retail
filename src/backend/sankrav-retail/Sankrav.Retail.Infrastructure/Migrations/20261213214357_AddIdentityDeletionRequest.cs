using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sankrav.Retail.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261213214357_AddIdentityDeletionRequest : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "account_deletion_requested_at",
            table: "users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_users_account_deletion_requested_at",
            table: "users",
            column: "account_deletion_requested_at",
            filter: "account_deletion_requested_at IS NOT NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_users_account_deletion_requested_at",
            table: "users");

        migrationBuilder.DropColumn(
            name: "account_deletion_requested_at",
            table: "users");
    }
}
