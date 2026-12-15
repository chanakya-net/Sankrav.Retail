namespace Sankrav.Retail.Infrastructure.Data.Records;

/// <summary>
/// Activation columns stored with the same name, type and nullability by every coverage activation record.
/// </summary>
internal interface ICoverageActivationRecord
{
    Guid ShopId { get; set; }
    Guid AccountId { get; set; }
    Guid EventId { get; set; }
    DateTimeOffset ActivatedAt { get; set; }
}
