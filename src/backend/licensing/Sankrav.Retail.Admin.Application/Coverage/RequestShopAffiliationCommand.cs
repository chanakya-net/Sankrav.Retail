using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>A request that a shop affiliate with <paramref name="Account"/>, awaiting its owner's consent.</summary>
public sealed record RequestShopAffiliationCommand(VerifiedBillingDelegation Proof, Guid Account, RequestShopAffiliationV1 Request)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(RequestShopAffiliationCommand);
}
