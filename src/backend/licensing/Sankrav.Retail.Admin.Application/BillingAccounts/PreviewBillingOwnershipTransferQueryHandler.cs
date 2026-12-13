using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.BillingAccounts;

/// <summary>Reads an ownership transfer proposal for its prospective owner.</summary>
public sealed class PreviewBillingOwnershipTransferQueryHandler(
    IBillingDelegationAccess access,
    IBillingOwnershipTransferStore store)
{
#pragma warning disable CA1062 // An early guard on message would change handler failure order.
    public Task<ErrorOr<BillingOwnershipProposalV1>> Handle(PreviewBillingOwnershipTransferQuery message, CancellationToken ct) =>
        access.ExecuteAsync(message.Proof, (_, token) => store.PreviewAsync(message.Transfer, token), ct);
#pragma warning restore CA1062
}
