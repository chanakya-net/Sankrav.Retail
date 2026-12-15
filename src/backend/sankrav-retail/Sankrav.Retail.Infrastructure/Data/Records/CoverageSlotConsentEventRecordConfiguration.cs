using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal sealed class CoverageSlotConsentEventRecordConfiguration
    : IEntityTypeConfiguration<CoverageSlotConsentEventRecord>
{
    public void Configure(EntityTypeBuilder<CoverageSlotConsentEventRecord> builder)
    {
        builder.ToTable("coverage_slot_consent_events", table => table.ExcludeFromMigrations());
        builder.HasKey(record => record.Id);
        builder.ConfigureConsentEvidence();
        builder.ConfigureCoverageConsentEvidence();
        builder
            .Property(record => record.AssignmentId)
            .HasColumnName("assignment_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.CoverageEndsAt)
            .HasColumnName("coverage_ends_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired(true);
    }
}
