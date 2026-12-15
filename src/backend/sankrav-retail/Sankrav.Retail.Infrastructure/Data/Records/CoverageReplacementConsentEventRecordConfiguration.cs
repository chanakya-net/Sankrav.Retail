using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal sealed class CoverageReplacementConsentEventRecordConfiguration
    : IEntityTypeConfiguration<CoverageReplacementConsentEventRecord>
{
    public void Configure(EntityTypeBuilder<CoverageReplacementConsentEventRecord> builder)
    {
        builder.ToTable("coverage_replacement_consent_events", table => table.ExcludeFromMigrations());
        builder.HasKey(record => record.Id);
        builder.ConfigureConsentEvidence();
        builder.ConfigureCoverageConsentEvidence();
        builder
            .Property(record => record.ReplacementId)
            .HasColumnName("replacement_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.EffectiveAt)
            .HasColumnName("effective_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired(true);
        builder
            .Property(record => record.OutgoingShopId)
            .HasColumnName("outgoing_shop_id")
            .HasColumnType("uuid")
            .IsRequired(true);
    }
}
