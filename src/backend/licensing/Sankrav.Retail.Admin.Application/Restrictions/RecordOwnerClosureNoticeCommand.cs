using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Restrictions;

/// <summary>The shop owner's notice of the closure proposal naming shop <paramref name="Shop"/>.</summary>
public sealed record RecordOwnerClosureNoticeCommand(VerifiedBillingDelegation Proof, Guid Shop, OwnerClosureNoticeV1 Notice)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(RecordOwnerClosureNoticeCommand);
}
