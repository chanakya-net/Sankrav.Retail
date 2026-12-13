namespace Sankrav.Retail.Admin.Infrastructure.Data.Records;

internal sealed class BillingMemberDisplayNameRecord
{
    public Guid MemberId { get; set; }
    public Guid AccountId { get; set; }
    public string? DisplayName { get; set; }
}
