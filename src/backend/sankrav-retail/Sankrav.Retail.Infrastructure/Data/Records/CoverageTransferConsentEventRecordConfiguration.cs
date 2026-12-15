using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal sealed class CoverageTransferConsentEventRecordConfiguration
    : IEntityTypeConfiguration<CoverageTransferConsentEventRecord>
{
    public void Configure(EntityTypeBuilder<CoverageTransferConsentEventRecord> builder)
    {
        builder.ToTable("coverage_transfer_consent_events", table => table.ExcludeFromMigrations());
        builder.HasKey(record => record.Id);
        builder.ConfigureConsentEvidence();
        ConfigureColumns(builder);
    }

    private static void ConfigureColumns(EntityTypeBuilder<CoverageTransferConsentEventRecord> builder)
    {
        builder
            .Property(record => record.DestinationAccountId)
            .HasColumnName("destination_account_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.TransferId)
            .HasColumnName("transfer_id")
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
            .Property(record => record.AffiliationRequestId)
            .HasColumnName("affiliation_request_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.AuthorityVersion)
            .HasColumnName("authority_version")
            .HasColumnType("bigint")
            .IsRequired(true);
        builder
            .Property(record => record.RequestHash)
            .HasColumnName("request_hash")
            .HasColumnType("text")
            .IsRequired(true);
        builder
            .Property(record => record.Generation)
            .HasColumnName("generation")
            .HasColumnType("integer")
            .IsRequired(true);
        builder
            .Property(record => record.Kind)
            .HasColumnName("kind")
            .HasColumnType("text")
            .IsRequired(true);
    }
}
