using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sankrav.Retail.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261221114920_TrackAccountBlockPosition : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<long>(
            name: "block_position",
            table: "users",
            type: "bigint",
            nullable: false,
            defaultValue: 0L);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "block_position",
            table: "users");
    }
}
