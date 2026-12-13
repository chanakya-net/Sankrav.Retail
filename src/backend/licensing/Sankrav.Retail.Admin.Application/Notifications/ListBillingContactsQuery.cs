using Sankrav.Retail.Admin.Application.Billing;

namespace Sankrav.Retail.Admin.Application.Notifications;

/// <summary>A page of the account's billing contacts, under the verified delegation <paramref name="Proof"/>.</summary>
public sealed record ListBillingContactsQuery(VerifiedBillingDelegation Proof, Guid Account, Guid? After)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ListBillingContactsQuery);
}
