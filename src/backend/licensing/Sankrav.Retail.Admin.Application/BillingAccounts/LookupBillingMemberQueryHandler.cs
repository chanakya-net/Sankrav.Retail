using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.BillingAccounts;

/// <summary>Finds a billing manager by actor; an empty or missing actor finds none.</summary>
public sealed class LookupBillingMemberQueryHandler(IBillingDelegationAccess access, IBillingInvitationStore store)
{
#pragma warning disable CA1062 // An early guard on message would change handler failure order.
    public Task<ErrorOr<BillingMemberLookupV1>> Handle(LookupBillingMemberQuery message, CancellationToken cancellationToken) =>
        access.ExecuteAsync<BillingMemberLookupV1>(message.Proof, async (_, ct) =>
            new BillingMemberLookupV1(message.Request.ActorId is { } actor && actor != Guid.Empty
                ? await store.FindManagerAsync(actor, ct) : null), cancellationToken);
#pragma warning restore CA1062
}
