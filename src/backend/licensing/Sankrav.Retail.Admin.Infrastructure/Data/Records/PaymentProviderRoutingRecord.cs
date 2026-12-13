namespace Sankrav.Retail.Admin.Infrastructure.Data.Records;

internal sealed class PaymentProviderRoutingRecord
{
    public int Id { get; set; }
    public long Revision { get; set; }
    public string? ProfileId { get; set; }
    public string? Pin { get; set; }
}
