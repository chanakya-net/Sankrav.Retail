using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.BillingAccounts;

/// <summary>Reads the recorded outcome of an ownership transfer acceptance by its operation key.</summary>
public sealed class RecoverBillingOwnershipAcceptanceQueryHandler(
    IBillingDelegationAccess access,
    IBillingOwnershipTransferStore store)
{
#pragma warning disable CA1062 // An early guard on message would change handler failure order.
    public Task<ErrorOr<BillingOwnershipOutcomeV1>> Handle(RecoverBillingOwnershipAcceptanceQuery message, CancellationToken ct) =>
        access.ExecuteAsync(message.Proof, (_, token) => store.RecoverAcceptAsync(message.Key, token), ct);
#pragma warning restore CA1062
}
