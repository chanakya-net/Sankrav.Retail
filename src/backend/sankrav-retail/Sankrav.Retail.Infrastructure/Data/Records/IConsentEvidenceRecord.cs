namespace Sankrav.Retail.Infrastructure.Data.Records;

/// <summary>
/// Actor evidence columns every consent record stores with the same name, type and nullability.
/// </summary>
internal interface IConsentEvidenceRecord
{
    Guid Id { get; set; }
    Guid ShopId { get; set; }
    Guid AccountId { get; set; }
    Guid ActorId { get; set; }
    Guid MembershipId { get; set; }
    Guid OperationKey { get; set; }
    DateTimeOffset RecordedAt { get; set; }
}
