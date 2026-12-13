using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Subscriptions;

/// <summary>The merchant read of a term's cancellation: the saved one, or what scheduling one now would cover.</summary>
public sealed class ReadCustomerSubscriptionCancellationQueryHandler(IBillingDelegationAccess access,
    SubscriptionCancellationDetails details)
{
    public Task<ErrorOr<SubscriptionCancellationDetailV1>> Handle(ReadCustomerSubscriptionCancellationQuery message,
        CancellationToken ct)
    {
        var (proof, account, term, after) = message;
        return access.ExecuteAsync<SubscriptionCancellationDetailV1>(proof, (_, token) =>
            details.ReadDetailAsync(account, term, after, commercial: true, savedOnly: false, token), ct);
    }
}
