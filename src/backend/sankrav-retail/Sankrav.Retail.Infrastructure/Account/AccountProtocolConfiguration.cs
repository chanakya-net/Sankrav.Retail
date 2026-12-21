using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sankrav.Retail.Infrastructure.Data.Records;

namespace Sankrav.Retail.Infrastructure.Account;

// The migration owns the exact defaults, constraints and filtered indexes on these transport tables.

internal sealed class AccountAttemptsRecordConfiguration : IEntityTypeConfiguration<AccountAttemptsRecord>
{
    public void Configure(EntityTypeBuilder<AccountAttemptsRecord> builder)
    {
        builder.ToTable("account_attempts", table => table.ExcludeFromMigrations());
        builder.HasKey(x => x.Handle);
    }
}

internal sealed class AccountAppAttemptsRecordConfiguration : IEntityTypeConfiguration<AccountAppAttemptsRecord>
{
    public void Configure(EntityTypeBuilder<AccountAppAttemptsRecord> builder)
    {
        builder.ToTable("account_app_attempts", table => table.ExcludeFromMigrations());
        builder.HasKey(x => x.Handle);
    }
}

internal sealed class AccountBindingsRecordConfiguration : IEntityTypeConfiguration<AccountBindingsRecord>
{
    public void Configure(EntityTypeBuilder<AccountBindingsRecord> builder)
    {
        builder.ToTable("account_bindings", table => table.ExcludeFromMigrations());
        builder.HasKey(x => new { x.Issuer, x.Sid });
    }
}

internal sealed class AccountEventInboxRecordConfiguration : IEntityTypeConfiguration<AccountEventInboxRecord>
{
    public void Configure(EntityTypeBuilder<AccountEventInboxRecord> builder)
    {
        builder.ToTable("account_event_inbox", table => table.ExcludeFromMigrations());
        builder.HasKey(x => new { x.Issuer, x.EventId });
    }
}

internal sealed class AccountLogoutInboxRecordConfiguration : IEntityTypeConfiguration<AccountLogoutInboxRecord>
{
    public void Configure(EntityTypeBuilder<AccountLogoutInboxRecord> builder)
    {
        builder.ToTable("account_logout_inbox", table => table.ExcludeFromMigrations());
        builder.HasKey(x => new { x.Issuer, x.Notice });
    }
}

internal sealed class AccountSignalsRecordConfiguration : IEntityTypeConfiguration<AccountSignalsRecord>
{
    public void Configure(EntityTypeBuilder<AccountSignalsRecord> builder)
    {
        builder.ToTable("account_signals", table => table.ExcludeFromMigrations());
        builder.HasKey(x => new { x.LinkId, x.Kind });
    }
}

internal sealed class AccountTerminationsRecordConfiguration : IEntityTypeConfiguration<AccountTerminationsRecord>
{
    public void Configure(EntityTypeBuilder<AccountTerminationsRecord> builder)
    {
        builder.ToTable("account_terminations", table => table.ExcludeFromMigrations());
        builder.HasKey(x => new { x.Issuer, x.Subject, x.Sid });
    }
}

internal sealed class AccountReviewsRecordConfiguration : IEntityTypeConfiguration<AccountReviewsRecord>
{
    public void Configure(EntityTypeBuilder<AccountReviewsRecord> builder)
    {
        builder.ToTable("account_reviews", table => table.ExcludeFromMigrations());
        builder.HasKey(x => new { x.Issuer, x.CaseId });
    }
}

internal sealed class AccountJoinAuditRecordConfiguration : IEntityTypeConfiguration<AccountJoinAuditRecord>
{
    public void Configure(EntityTypeBuilder<AccountJoinAuditRecord> builder)
    {
        builder.ToTable("account_join_audit", table => table.ExcludeFromMigrations());
        builder.HasKey(x => x.InvitationId);
    }
}

internal sealed class AccountLeaseRecordConfiguration : IEntityTypeConfiguration<AccountLeaseRecord>
{
    public void Configure(EntityTypeBuilder<AccountLeaseRecord> builder)
    {
        builder.ToTable("account_lease", table => table.ExcludeFromMigrations());
        builder.HasKey(x => x.Id);
    }
}

internal sealed class AccountCollisionsRecordConfiguration : IEntityTypeConfiguration<AccountCollisionsRecord>
{
    public void Configure(EntityTypeBuilder<AccountCollisionsRecord> builder)
    {
        builder.ToTable("account_collisions", table => table.ExcludeFromMigrations());
        builder.HasKey(x => new { x.Issuer, x.Subject });
    }
}
