using Sankrav.Retail.Admin.Application.Billing;

namespace Sankrav.Retail.Admin.Application.BillingAccounts;

/// <summary>The recorded outcome of the ownership transfer issue with operation key <paramref name="Key"/>.</summary>
public sealed record RecoverBillingOwnershipIssueQuery(VerifiedBillingDelegation Proof, Guid Key)
{
    /// <summary>The proof is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(RecoverBillingOwnershipIssueQuery);
}
