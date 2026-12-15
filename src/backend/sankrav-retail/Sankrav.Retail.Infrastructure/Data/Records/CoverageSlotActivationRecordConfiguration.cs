using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal sealed class CoverageSlotActivationRecordConfiguration
    : IEntityTypeConfiguration<CoverageSlotActivationRecord>
{
    public void Configure(EntityTypeBuilder<CoverageSlotActivationRecord> builder)
    {
        builder.ToTable("coverage_slot_activations", table => table.ExcludeFromMigrations());
        builder.HasKey(record => record.AssignmentId);
        builder
            .Property(record => record.AssignmentId)
            .HasColumnName("assignment_id")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired(true);
        builder.ConfigureCoverageActivation();
    }
}
