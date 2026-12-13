using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>What a transfer of one shop from <paramref name="Source"/> would carry, before it is requested.</summary>
public sealed record PreviewCustomerCoverageTransferQuery(VerifiedBillingDelegation Proof, Guid Source, Guid Term,
    PreviewCoverageTransferV1 Request)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(PreviewCustomerCoverageTransferQuery);
}
