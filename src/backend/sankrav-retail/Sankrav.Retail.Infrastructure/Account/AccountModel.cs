using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Infrastructure.Account;

internal sealed class AccountTombstoneConfiguration : IEntityTypeConfiguration<AccountTombstone>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<AccountTombstone> tombstone)
    {
        tombstone.ToTable("account_tombstones", table => table.ExcludeFromMigrations());
        tombstone.HasKey(t => new { t.Issuer, t.Subject, t.Sid });
    }
}

internal sealed class AccountLinkConfiguration : IEntityTypeConfiguration<AccountLink>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<AccountLink> links)
    {
        links.ToTable("account_links");
        links.HasKey(l => l.Id);
        links.HasOne<User>().WithMany().HasForeignKey(l => l.UserId);
        links.HasIndex(l => new { l.Issuer, l.Subject }).IsUnique();
        links.HasIndex(l => l.UserId).IsUnique().HasFilter("NOT retired");
    }
}

internal sealed class AccountCursorConfiguration : IEntityTypeConfiguration<AccountCursor>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<AccountCursor> stream)
    {
        stream.ToTable("account_streams");
        stream.HasKey(s => s.Issuer);
        stream.Property<Guid?>("RevokedThrough");
    }
}
