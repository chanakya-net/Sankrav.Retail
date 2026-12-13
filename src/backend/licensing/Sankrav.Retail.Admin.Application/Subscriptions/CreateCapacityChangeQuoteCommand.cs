using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Subscriptions;

/// <summary>A frozen capacity-increase quote for <paramref name="Term"/>.</summary>
public sealed record CreateCapacityChangeQuoteCommand(VerifiedBillingDelegation Proof, Guid Account, Guid Term,
    CreateCapacityChangeQuoteV1 Request)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(CreateCapacityChangeQuoteCommand);
}
