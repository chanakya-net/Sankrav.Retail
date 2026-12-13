using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sankrav.Retail.Infrastructure.Migrations;

/// <inheritdoc />
public partial class AddSaleReturnDueAllocations : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "due_allocations",
            table: "sale_returns",
            type: "jsonb",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "due_allocations",
            table: "sale_returns");
    }
}
