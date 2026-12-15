using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal sealed class AppliedShopCapacityRecordConfiguration
    : IEntityTypeConfiguration<AppliedShopCapacityRecord>
{
    public void Configure(EntityTypeBuilder<AppliedShopCapacityRecord> builder)
    {
        builder.ToTable("applied_shop_capacity", table => table.ExcludeFromMigrations());
        builder.HasKey(record => new { record.ShopId, record.TermId, record.Revision });
        builder.ConfigureAppliedShop();
        builder
            .Property(record => record.TermId)
            .HasColumnName("term_id")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired(true);
        builder
            .Property(record => record.Revision)
            .HasColumnName("revision")
            .HasColumnType("bigint")
            .ValueGeneratedNever()
            .IsRequired(true);
    }
}
