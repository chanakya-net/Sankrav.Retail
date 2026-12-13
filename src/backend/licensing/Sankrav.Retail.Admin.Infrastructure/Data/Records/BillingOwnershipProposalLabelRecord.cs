namespace Sankrav.Retail.Admin.Infrastructure.Data.Records;

internal sealed class BillingOwnershipProposalLabelRecord
{
    public Guid TransferId { get; set; }
    public string OwnerReference { get; set; } = null!;
    public string? OwnerDisplayName { get; set; }
}
