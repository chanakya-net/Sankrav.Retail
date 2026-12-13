using ErrorOr;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Billing;

/// <summary>Authorises the delegated actor's live access to the named billing account.</summary>
public sealed class ReadBillingAccountAccessQueryHandler(IBillingDelegationAccess access)
{
#pragma warning disable CA1062 // An early guard on message would change handler failure order.
    public Task<ErrorOr<BillingAccountAccessV1>> Handle(ReadBillingAccountAccessQuery message, CancellationToken ct) =>
        access.AuthorizeAsync(message.Proof, ct);
#pragma warning restore CA1062
}
