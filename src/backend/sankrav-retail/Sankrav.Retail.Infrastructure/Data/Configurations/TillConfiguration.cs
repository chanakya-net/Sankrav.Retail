using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.ValueObjects;
using Sankrav.Retail.Infrastructure.Data.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Configurations;

internal sealed class TillConfiguration : IEntityTypeConfiguration<Till>
{
    public void Configure(EntityTypeBuilder<Till> b)
    {
        b.ToTable(
            "tills",
            t => t.HasCheckConstraint(
                "ck_tills_name",
                "length(btrim(name)) BETWEEN 1 AND 100 AND length(btrim(normalized_name)) BETWEEN 1 AND 100"));
        b.HasKey(x => x.Id);
        b.HasAlternateKey(x => new { x.Id, x.ShopId });
        b.Property(x => x.Name).HasMaxLength(100);
        b.Property(x => x.NormalizedName).HasMaxLength(100);
        b.HasIndex(x => new { x.ShopId, x.NormalizedName }).IsUnique().HasFilter("owner_user_id IS NULL");
        b.HasIndex(x => new { x.ShopId, x.OwnerUserId }).IsUnique().HasFilter("owner_user_id IS NOT NULL");
        b.HasOne<Shop>().WithMany().HasForeignKey(x => x.ShopId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ShopMembership>().WithMany().HasPrincipalKey(x => new { x.ShopId, x.UserId })
            .HasForeignKey(x => new { x.ShopId, UserId = x.CreatedBy }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ShopMembership>().WithMany().HasPrincipalKey(x => new { x.ShopId, x.UserId })
            .HasForeignKey(x => new { x.ShopId, UserId = x.OwnerUserId }).OnDelete(DeleteBehavior.Restrict);
    }
}
