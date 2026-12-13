using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.BillingAccounts;

/// <summary>Reads one page of the ownership transfers addressed to the delegated actor.</summary>
public sealed class ReadBillingOwnershipInboxQueryHandler(IBillingDelegationAccess access, IBillingOwnershipTransferStore store)
{
#pragma warning disable CA1062 // An early guard on message would change handler failure order.
    public Task<ErrorOr<BillingOwnershipInboxV1>> Handle(ReadBillingOwnershipInboxQuery message, CancellationToken ct) =>
        access.ExecuteAsync<BillingOwnershipInboxV1>(message.Proof,
            async (_, token) => await store.InboxAsync(message.After, token), ct);
#pragma warning restore CA1062
}
