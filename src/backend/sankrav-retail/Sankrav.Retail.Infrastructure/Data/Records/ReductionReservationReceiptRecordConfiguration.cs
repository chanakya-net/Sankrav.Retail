using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal sealed class ReductionReservationReceiptRecordConfiguration
    : IEntityTypeConfiguration<ReductionReservationReceiptRecord>
{
    public void Configure(EntityTypeBuilder<ReductionReservationReceiptRecord> builder)
    {
        builder.ToTable("reduction_reservation_receipts", table => table.ExcludeFromMigrations());
        builder.HasKey(record => record.EventId);
        builder.ConfigureSignedReceipt();
        ConfigureColumns(builder);
    }

    private static void ConfigureColumns(EntityTypeBuilder<ReductionReservationReceiptRecord> builder)
    {
        builder
            .Property(record => record.ScheduleId)
            .HasColumnName("schedule_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.OrderId)
            .HasColumnName("order_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.Generation)
            .HasColumnName("generation")
            .HasColumnType("bigint")
            .IsRequired(true);
        builder
            .Property(record => record.FenceHash)
            .HasColumnName("fence_hash")
            .HasColumnType("text")
            .IsRequired(false);
        builder
            .Property(record => record.Reason)
            .HasColumnName("reason")
            .HasColumnType("text")
            .IsRequired(false);
    }
}
