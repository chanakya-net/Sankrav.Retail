namespace Sankrav.Retail.Infrastructure.Data.Records;

/// <summary>
/// Signed licensing receipt columns stored with the same name, type and nullability by every signed decision record.
/// </summary>
internal interface ISignedReceiptRecord
{
    Guid AccountId { get; set; }
    Guid TermId { get; set; }
    Guid EventId { get; set; }
    string Phase { get; set; }
    DateTimeOffset ExpiresAt { get; set; }
    string Digest { get; set; }
    string Outcome { get; set; }
    byte[] Command { get; set; }
    string Assertion { get; set; }
    string PublicKey { get; set; }
}
