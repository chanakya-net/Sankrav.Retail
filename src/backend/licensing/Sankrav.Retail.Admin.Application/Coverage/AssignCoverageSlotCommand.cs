using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>A request that an unused paid slot of <paramref name="Term"/> cover a shop, awaiting its owner's consent.</summary>
public sealed record AssignCoverageSlotCommand(VerifiedBillingDelegation Proof, Guid Account, Guid Term,
    AssignUnusedCoverageSlotV1 Request)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(AssignCoverageSlotCommand);
}
