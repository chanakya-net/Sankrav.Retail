using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal sealed class CoverageReplacementActivationRecordConfiguration
    : IEntityTypeConfiguration<CoverageReplacementActivationRecord>
{
    public void Configure(EntityTypeBuilder<CoverageReplacementActivationRecord> builder)
    {
        builder.ToTable("coverage_replacement_activations", table => table.ExcludeFromMigrations());
        builder.HasKey(record => record.ReplacementId);
        builder
            .Property(record => record.ReplacementId)
            .HasColumnName("replacement_id")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired(true);
        builder.ConfigureCoverageActivation();
    }
}
