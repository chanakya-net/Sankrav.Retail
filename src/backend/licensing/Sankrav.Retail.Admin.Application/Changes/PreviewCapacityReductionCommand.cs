using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Changes;

/// <summary>A renewal capacity reduction preview for <paramref name="Term"/>.</summary>
public sealed record PreviewCapacityReductionCommand(VerifiedBillingDelegation Proof, Guid Account, Guid Term,
    CreateCapacityReductionPreviewV1 Request)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(PreviewCapacityReductionCommand);
}
