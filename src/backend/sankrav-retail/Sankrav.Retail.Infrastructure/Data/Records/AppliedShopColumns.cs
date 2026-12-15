using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal static class AppliedShopColumns
{
    public static void ConfigureAppliedShop<TRecord>(this EntityTypeBuilder<TRecord> builder)
        where TRecord : class, IAppliedShopRecord
    {
        builder
            .Property(record => record.ShopId)
            .HasColumnName("shop_id")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired(true);
        builder
            .Property(record => record.AccountId)
            .HasColumnName("account_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.AffiliationId)
            .HasColumnName("affiliation_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.AppliedEvent)
            .HasColumnName("applied_event")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.Members)
            .HasColumnName("members")
            .HasColumnType("integer")
            .IsRequired(true);
        builder
            .Property(record => record.PaidThrough)
            .HasColumnName("paid_through")
            .HasColumnType("timestamp with time zone")
            .IsRequired(true);
    }
}
