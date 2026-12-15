namespace Sankrav.Retail.Infrastructure.Data.Records;

internal sealed class CoverageReplacementActivationRecord : ICoverageActivationRecord
{
    public Guid ReplacementId { get; set; }
    public Guid ShopId { get; set; }
    public Guid AccountId { get; set; }
    public Guid EventId { get; set; }
    public DateTimeOffset ActivatedAt { get; set; }
}
