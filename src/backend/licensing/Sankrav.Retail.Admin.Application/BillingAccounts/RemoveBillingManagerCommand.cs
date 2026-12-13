using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.BillingAccounts;

/// <summary>The removal of billing manager <paramref name="MemberId"/> under the verified delegation.</summary>
public sealed record RemoveBillingManagerCommand(VerifiedBillingDelegation Proof, Guid MemberId, RemoveBillingManagerV1 Request)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(RemoveBillingManagerCommand);
}
