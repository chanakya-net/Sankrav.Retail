namespace Sankrav.Retail.Admin.Infrastructure.Data.Records;

internal sealed class ShopAffiliationDeliveryUseRecord
{
    public Guid ReplayId { get; set; }
    public Guid AccountId { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
}
