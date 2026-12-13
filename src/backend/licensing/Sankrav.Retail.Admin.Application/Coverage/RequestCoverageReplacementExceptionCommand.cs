using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>A request that a replacement shop start before <paramref name="Term"/>'s renewal, for provider review.</summary>
public sealed record RequestCoverageReplacementExceptionCommand(VerifiedBillingDelegation Proof, Guid Account, Guid Term,
    RequestCoverageReplacementExceptionV1 Request)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(RequestCoverageReplacementExceptionCommand);
}
