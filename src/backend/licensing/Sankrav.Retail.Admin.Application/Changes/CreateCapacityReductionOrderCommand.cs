using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Changes;

/// <summary>The renewal checkout order of scheduled reduction <paramref name="ScheduleId"/>.</summary>
public sealed record CreateCapacityReductionOrderCommand(VerifiedBillingDelegation Proof, Guid Account, Guid Term, Guid ScheduleId,
    CreateReductionOrderV1 Request)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(CreateCapacityReductionOrderCommand);
}
