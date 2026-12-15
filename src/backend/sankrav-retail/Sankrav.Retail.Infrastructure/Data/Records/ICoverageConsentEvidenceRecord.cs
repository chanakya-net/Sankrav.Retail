namespace Sankrav.Retail.Infrastructure.Data.Records;

/// <summary>
/// Term and seat evidence columns shared by the coverage exception, replacement and slot consent events.
/// </summary>
internal interface ICoverageConsentEvidenceRecord : IConsentEvidenceRecord
{
    Guid AffiliationRequestId { get; set; }
    Guid TermId { get; set; }
    long AuthorityVersion { get; set; }
    string Kind { get; set; }
    DateTimeOffset ExpiresAt { get; set; }
    int MemberAllowance { get; set; }
    int? ActiveMembers { get; set; }
    string? SeatHash { get; set; }
}
