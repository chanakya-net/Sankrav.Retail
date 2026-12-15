using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal sealed class CoverageExceptionConsentEventRecordConfiguration
    : IEntityTypeConfiguration<CoverageExceptionConsentEventRecord>
{
    public void Configure(EntityTypeBuilder<CoverageExceptionConsentEventRecord> builder)
    {
        builder.ToTable("coverage_exception_consent_events", table => table.ExcludeFromMigrations());
        builder.HasKey(record => record.Id);
        builder.ConfigureConsentEvidence();
        builder.ConfigureCoverageConsentEvidence();
        ConfigureColumns(builder);
    }

    private static void ConfigureColumns(EntityTypeBuilder<CoverageExceptionConsentEventRecord> builder)
    {
        builder
            .Property(record => record.ExceptionId)
            .HasColumnName("exception_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.ProposalRevision)
            .HasColumnName("proposal_revision")
            .HasColumnType("bigint")
            .IsRequired(true);
        builder
            .Property(record => record.TermsDigest)
            .HasColumnName("terms_digest")
            .HasColumnType("text")
            .IsRequired(true);
        builder
            .Property(record => record.Leg)
            .HasColumnName("leg")
            .HasColumnType("text")
            .IsRequired(true);
        builder
            .Property(record => record.RequestedEarlyStartAt)
            .HasColumnName("requested_early_start_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired(true);
        builder
            .Property(record => record.PaidCutoverAt)
            .HasColumnName("paid_cutover_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired(true);
        builder
            .Property(record => record.NormalRenewalAt)
            .HasColumnName("normal_renewal_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired(true);
        builder
            .Property(record => record.OverlapDisposition)
            .HasColumnName("overlap_disposition")
            .HasColumnType("text")
            .IsRequired(true);
    }
}
