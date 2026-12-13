using Sankrav.Retail.Admin.Application.Billing;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>The consent decision the caller recorded under <paramref name="Key"/>.</summary>
public sealed record RecoverCoverageTransferConsentQuery(VerifiedBillingDelegation Proof, Guid Account, Guid Transfer,
    string Purpose, Guid Key)
{
    /// <summary>The proof is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(RecoverCoverageTransferConsentQuery);
}
