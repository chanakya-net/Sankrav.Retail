using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal sealed class AppliedShopReductionRecordConfiguration
    : IEntityTypeConfiguration<AppliedShopReductionRecord>
{
    public void Configure(EntityTypeBuilder<AppliedShopReductionRecord> builder)
    {
        builder.ToTable("applied_shop_reductions", table => table.ExcludeFromMigrations());
        builder.HasKey(
                record => new { record.ShopId, record.PredecessorTermId, record.SuccessorTermId });
        builder.ConfigureAppliedShop();
        ConfigureColumns(builder);
    }

    private static void ConfigureColumns(EntityTypeBuilder<AppliedShopReductionRecord> builder)
    {
        builder
            .Property(record => record.PredecessorTermId)
            .HasColumnName("predecessor_term_id")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired(true);
        builder
            .Property(record => record.SuccessorTermId)
            .HasColumnName("successor_term_id")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired(true);
        builder
            .Property(record => record.ScheduleId)
            .HasColumnName("schedule_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.Generation)
            .HasColumnName("generation")
            .HasColumnType("bigint")
            .IsRequired(true);
        builder
            .Property(record => record.StartsAt)
            .HasColumnName("starts_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired(true);
    }
}
