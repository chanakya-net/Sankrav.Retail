using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal sealed class ShopAffiliationConsentEventRecordConfiguration
    : IEntityTypeConfiguration<ShopAffiliationConsentEventRecord>
{
    public void Configure(EntityTypeBuilder<ShopAffiliationConsentEventRecord> builder)
    {
        builder.ToTable("shop_affiliation_consent_events", table => table.ExcludeFromMigrations());
        builder.HasKey(record => record.Id);
        builder.ConfigureConsentEvidence();
        ConfigureColumns(builder);
    }

    private static void ConfigureColumns(EntityTypeBuilder<ShopAffiliationConsentEventRecord> builder)
    {
        builder
            .Property(record => record.RequestId)
            .HasColumnName("request_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.AuthorityVersion)
            .HasColumnName("authority_version")
            .HasColumnType("bigint")
            .IsRequired(true);
        builder
            .Property(record => record.Kind)
            .HasColumnName("kind")
            .HasColumnType("text")
            .IsRequired(true);
        builder
            .Property(record => record.TermId)
            .HasColumnName("term_id")
            .HasColumnType("uuid")
            .IsRequired(false);
        builder
            .Property(record => record.ShopName)
            .HasColumnName("shop_name")
            .HasColumnType("text")
            .IsRequired(true);
        builder
            .Property(record => record.OwnerName)
            .HasColumnName("owner_name")
            .HasColumnType("text")
            .IsRequired(true);
        builder
            .Property(record => record.RequestExpiresAt)
            .HasColumnName("request_expires_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired(true);
    }
}
