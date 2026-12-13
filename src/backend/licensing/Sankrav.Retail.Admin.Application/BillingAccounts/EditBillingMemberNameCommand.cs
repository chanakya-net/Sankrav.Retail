using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.BillingAccounts;

/// <summary>The delegated actor's edit of its own display name in the account.</summary>
public sealed record EditBillingMemberNameCommand(VerifiedBillingDelegation Proof, EditBillingMemberNameV1 Request)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(EditBillingMemberNameCommand);
}
