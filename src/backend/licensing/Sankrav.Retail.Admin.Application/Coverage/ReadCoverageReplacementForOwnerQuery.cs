using Sankrav.Retail.Admin.Application.Billing;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>A coverage replacement of <paramref name="Account"/>, as the incoming shop's owner reviews it.</summary>
public sealed record ReadCoverageReplacementForOwnerQuery(VerifiedBillingDelegation Proof, Guid Account, Guid Shop, Guid Replacement)
{
    /// <summary>The proof is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ReadCoverageReplacementForOwnerQuery);
}
