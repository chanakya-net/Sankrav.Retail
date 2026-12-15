using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal sealed class CapacityReservationReceiptRecordConfiguration
    : IEntityTypeConfiguration<CapacityReservationReceiptRecord>
{
    public void Configure(EntityTypeBuilder<CapacityReservationReceiptRecord> builder)
    {
        builder.ToTable("capacity_reservation_receipts", table => table.ExcludeFromMigrations());
        builder.HasKey(record => record.EventId);
        builder.ConfigureSignedReceipt();
        builder
            .Property(record => record.OrderId)
            .HasColumnName("order_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.Revision)
            .HasColumnName("revision")
            .HasColumnType("bigint")
            .IsRequired(true);
        builder
            .Property(record => record.FenceHash)
            .HasColumnName("fence_hash")
            .HasColumnType("text")
            .IsRequired(false);
    }
}
