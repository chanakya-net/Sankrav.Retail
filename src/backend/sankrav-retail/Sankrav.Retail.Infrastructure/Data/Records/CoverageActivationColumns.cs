using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal static class CoverageActivationColumns
{
    public static void ConfigureCoverageActivation<TRecord>(this EntityTypeBuilder<TRecord> builder)
        where TRecord : class, ICoverageActivationRecord
    {
        builder
            .Property(record => record.ShopId)
            .HasColumnName("shop_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.AccountId)
            .HasColumnName("account_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.EventId)
            .HasColumnName("event_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.ActivatedAt)
            .HasColumnName("activated_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired(true);
    }
}
