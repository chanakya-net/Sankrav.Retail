using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Payments;

/// <summary>The acceptance of the reviewed quote of <paramref name="Order"/>, or the replay of an earlier one.</summary>
public sealed record AcceptCheckoutOrderCommand(VerifiedBillingDelegation Proof, Guid Account, Guid Order,
    AcceptCheckoutQuoteV1 Request)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(AcceptCheckoutOrderCommand);
}
