using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sankrav.Retail.Infrastructure.Data.Records;

internal static class SignedReceiptColumns
{
    public static void ConfigureSignedReceipt<TRecord>(this EntityTypeBuilder<TRecord> builder)
        where TRecord : class, ISignedReceiptRecord
    {
        builder
            .Property(record => record.AccountId)
            .HasColumnName("account_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.TermId)
            .HasColumnName("term_id")
            .HasColumnType("uuid")
            .IsRequired(true);
        builder
            .Property(record => record.EventId)
            .HasColumnName("event_id")
            .HasColumnType("uuid")
            .ValueGeneratedNever()
            .IsRequired(true);
        builder
            .Property(record => record.Phase)
            .HasColumnName("phase")
            .HasColumnType("text")
            .IsRequired(true);
        builder
            .Property(record => record.ExpiresAt)
            .HasColumnName("expires_at")
            .HasColumnType("timestamp with time zone")
            .IsRequired(true);
        builder
            .Property(record => record.Digest)
            .HasColumnName("digest")
            .HasColumnType("text")
            .IsRequired(true);
        builder
            .Property(record => record.Outcome)
            .HasColumnName("outcome")
            .HasColumnType("text")
            .IsRequired(true);
        builder
            .Property(record => record.Command)
            .HasColumnName("command")
            .HasColumnType("bytea")
            .IsRequired(true);
        builder
            .Property(record => record.Assertion)
            .HasColumnName("assertion")
            .HasColumnType("text")
            .IsRequired(true);
        builder
            .Property(record => record.PublicKey)
            .HasColumnName("public_key")
            .HasColumnType("text")
            .IsRequired(true);
    }
}
