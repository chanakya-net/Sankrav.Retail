namespace Sankrav.Retail.Infrastructure.Data.Records;

/// <summary>
/// Applied shop columns stored with the same name, type and nullability by the applied capacity and reduction records.
/// </summary>
internal interface IAppliedShopRecord
{
    Guid ShopId { get; set; }
    Guid AccountId { get; set; }
    Guid AffiliationId { get; set; }
    Guid AppliedEvent { get; set; }
    int Members { get; set; }
    DateTimeOffset PaidThrough { get; set; }
}
