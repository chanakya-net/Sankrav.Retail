using Sankrav.Retail.Admin.Application.Billing;

namespace Sankrav.Retail.Admin.Application.Changes;

/// <summary>One page of the shops scheduled reduction <paramref name="Schedule"/> froze, after <paramref name="After"/>.</summary>
public sealed record ReadCapacityReductionShopsQuery(VerifiedBillingDelegation Proof, Guid Account, Guid Term, Guid Schedule,
    Guid? After)
{
    /// <summary>The proof is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ReadCapacityReductionShopsQuery);
}
