using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Payments;

/// <summary>The server-to-server verification of <paramref name="Attempt"/>, after the browser reports its outcome.</summary>
public sealed record VerifyCheckoutPaymentCommand(VerifiedBillingDelegation Proof, Guid Account, Guid Order, Guid Attempt,
    VerifyCheckoutPaymentV1 Request)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(VerifyCheckoutPaymentCommand);
}
