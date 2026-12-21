namespace Sankrav.Retail.Shared.Contracts.V1;

/// <summary>Signed merchant-to-licensing query for a deletion review. No account details cross the boundary.</summary>
public sealed record AccountOwnershipV1(Guid MerchantUserId)
{
    public const string Path = "/internal/licensing/v1/merchant-events/billing-ownership";
}

public sealed record AccountOwnershipResultV1(Guid MerchantUserId, bool? IsOwner);
