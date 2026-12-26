using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Infrastructure.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261227020000_ReviewDelivery")]
public sealed class ReviewDelivery : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        migrationBuilder.Sql("""
            ALTER TABLE account_signals ADD COLUMN background_attempts integer NOT NULL DEFAULT 0;
            ALTER TABLE account_reviews ADD COLUMN delivery_attempts integer NOT NULL DEFAULT 0,
                ADD COLUMN delivery_parked boolean NOT NULL DEFAULT false;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        ArgumentNullException.ThrowIfNull(migrationBuilder);
        migrationBuilder.Sql("""
            DO $guard$
            BEGIN
                IF EXISTS (SELECT FROM account_signals WHERE background_attempts>0) THEN
                    RAISE EXCEPTION 'Preserve signal delivery state before schema downgrade';
                END IF;
                IF EXISTS (SELECT FROM account_reviews WHERE delivery_attempts>0 OR delivery_parked) THEN
                    RAISE EXCEPTION 'Preserve pending review delivery state before schema downgrade';
                END IF;
            END $guard$;
            ALTER TABLE account_signals DROP COLUMN background_attempts;
            ALTER TABLE account_reviews DROP COLUMN delivery_attempts, DROP COLUMN delivery_parked;
            """);
    }
}
