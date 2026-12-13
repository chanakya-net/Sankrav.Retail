using Sankrav.Retail.Admin.Application.Billing;

namespace Sankrav.Retail.Admin.Application.Changes;

/// <summary>The active scheduled capacity reduction of <paramref name="Term"/>.</summary>
public sealed record ReadCapacityReductionQuery(VerifiedBillingDelegation Proof, Guid Account, Guid Term)
{
    /// <summary>The proof is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ReadCapacityReductionQuery);
}
