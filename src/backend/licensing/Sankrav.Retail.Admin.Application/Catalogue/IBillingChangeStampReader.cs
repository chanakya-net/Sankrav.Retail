using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Catalogue;

/// <summary>
/// Reads the opaque catalogue and account change stamps a short-lived delegation may observe, rechecking the
/// assertion and the actor's live account authority in a read-only transaction of its own.
/// </summary>
public interface IBillingChangeStampReader
{
    Task<ErrorOr<BillingChangeStampsV1>> ReadAsync(VerifiedBillingDelegation proof, CancellationToken ct);
}
