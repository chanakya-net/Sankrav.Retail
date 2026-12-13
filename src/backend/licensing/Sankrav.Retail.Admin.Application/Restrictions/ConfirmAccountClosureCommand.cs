using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Restrictions;

/// <summary>The billing owner's confirmation of closure proposal <paramref name="ProposalId"/>.</summary>
public sealed record ConfirmAccountClosureCommand(VerifiedBillingDelegation Proof, Guid Account, Guid ProposalId,
    ConfirmAccountClosureV1 Input)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ConfirmAccountClosureCommand);
}
