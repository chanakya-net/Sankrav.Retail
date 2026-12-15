using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal sealed class ShopClosureConsentRecordConfiguration
    : IEntityTypeConfiguration<ShopClosureConsentRecord>
{
    public void Configure(EntityTypeBuilder<ShopClosureConsentRecord> builder)
    {
        builder.ToTable("shop_closure_consents", table => table.ExcludeFromMigrations());
        builder.HasKey(record => record.Id);
        builder.ConfigureConsentEvidence();
        ConfigureColumns(builder);
    }

    private static void ConfigureColumns(EntityTypeBuilder<ShopClosureConsentRecord> builder)
    {
        builder
            .Property(record => record.AffiliationId)
            .HasColumnName("affiliation_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.ProposalId)
            .HasColumnName("proposal_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.IsAccountClosure)
            .HasColumnName("is_account_closure")
            .HasColumnType("boolean")
            .IsRequired(true);
        builder
            .Property(record => record.OwnerVersion)
            .HasColumnName("owner_version")
            .HasColumnType("bigint")
            .IsRequired(true);
        builder
            .Property(record => record.ClosureVersion)
            .HasColumnName("closure_version")
            .HasColumnType("bigint")
            .IsRequired(true);
        builder
            .Property(record => record.ScopeDigest)
            .HasColumnName("scope_digest")
            .HasColumnType("text")
            .IsRequired(true);
        builder
            .Property(record => record.WorkDigest)
            .HasColumnName("work_digest")
            .HasColumnType("text")
            .IsRequired(true);
        builder
            .Property(record => record.Evidence)
            .HasColumnName("evidence")
            .HasColumnType("jsonb")
            .IsRequired(true);
    }
}
