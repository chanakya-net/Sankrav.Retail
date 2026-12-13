using Sankrav.Retail.Admin.Application.Billing;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>The shop affiliation requests and terms of <paramref name="Account"/>.</summary>
public sealed record ListShopAffiliationsQuery(VerifiedBillingDelegation Proof, Guid Account)
{
    /// <summary>The proof is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ListShopAffiliationsQuery);
}
