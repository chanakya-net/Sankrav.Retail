using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sankrav.Retail.Infrastructure.Migrations;

/// <inheritdoc />
public partial class _20261224145426_PurgeOfflineExpiryEvidence : Migration
{
    private static readonly string[] RetentionIndexColumns = ["shop_id", "captured_at"];

    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateIndex(
            name: "ix_offline_expiry_evidence_shop_id_captured_at",
            table: "offline_expiry_evidence",
            columns: RetentionIndexColumns);

        // Evidence still never changes, but the application may now delete it once its retention period is over.
        migrationBuilder.Sql("""
            DROP TRIGGER offline_expiry_evidence_immutable ON public.offline_expiry_evidence;
            CREATE TRIGGER offline_expiry_evidence_immutable BEFORE UPDATE ON public.offline_expiry_evidence
                FOR EACH ROW EXECUTE FUNCTION public.expiry_reject_revision_mutation();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER offline_expiry_evidence_immutable ON public.offline_expiry_evidence;
            CREATE TRIGGER offline_expiry_evidence_immutable BEFORE DELETE OR UPDATE ON public.offline_expiry_evidence
                FOR EACH ROW EXECUTE FUNCTION public.expiry_reject_revision_mutation();
            """);

        migrationBuilder.DropIndex(
            name: "ix_offline_expiry_evidence_shop_id_captured_at",
            table: "offline_expiry_evidence");
    }
}
