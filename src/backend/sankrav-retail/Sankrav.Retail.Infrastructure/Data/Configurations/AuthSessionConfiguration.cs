using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Configurations;

internal sealed class AuthSessionConfiguration : IEntityTypeConfiguration<AuthSession>
{
    public void Configure(EntityTypeBuilder<AuthSession> builder)
    {
        builder.ToTable("auth_sessions");

        builder.HasKey(s => s.Id);
        builder.HasOne<AccountLink>().WithMany().HasForeignKey(s => s.AccountLinkId);
        builder.HasIndex(s => s.ProviderSid).HasFilter("revoked_at IS NULL");

        builder.Property(s => s.SecurityVersion).IsRequired();
        builder.Property(s => s.ScopeVersion).IsRequired();
        builder.Property(s => s.RecoveryEpoch).IsRequired().HasMaxLength(64);
        builder.Property(s => s.LastSeenAt).IsRequired();
        builder.Property(s => s.ExpiresAt).IsRequired();
        builder.Property(s => s.DeviceLabel).HasMaxLength(64);
        builder.Property(s => s.UserAgent).HasMaxLength(DeviceMetadata.UserAgentMaxLength);
        builder.Property(s => s.CreatedFromIp).HasMaxLength(DeviceMetadata.IpAddressMaxLength);
        builder.Property(s => s.RevocationReason).HasMaxLength(64);

        builder.HasOne(s => s.User)
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // Every protected request resolves a session by id; listing a user's own devices and
        // revoking all of them are the other two access paths.
        builder.HasIndex(s => new { s.UserId, s.RevokedAt });

        // Account maintenance looks for long-expired sessions on every pass.
        builder.HasIndex(s => s.ExpiresAt);

        // Sessions, users and refresh tokens are account-scoped. OnTokenValidated runs before
        // the request's RLS context exists. The repository enforces per-user scope.
    }
}
