using Sankrav.Retail.Admin.Application.Billing;

namespace Sankrav.Retail.Admin.Application.Restrictions;

/// <summary>The shop owner's view of the closure proposal naming shop <paramref name="Shop"/>.</summary>
public sealed record ReadOwnerClosureProposalQuery(VerifiedBillingDelegation Proof, Guid Account, Guid Shop, Guid Affiliation)
{
    /// <summary>The proof is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ReadOwnerClosureProposalQuery);
}
