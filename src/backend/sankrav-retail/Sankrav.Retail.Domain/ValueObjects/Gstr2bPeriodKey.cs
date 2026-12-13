namespace Sankrav.Retail.Domain.ValueObjects;

public sealed record Gstr2bPeriodKey(Guid ShopId, string RecipientGstin, GstReturnMonth ReturnPeriod);
