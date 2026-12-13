using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Subscriptions;

/// <summary>One page of the shops a quote froze, bound to its account, term and quote; never derived from the caller.</summary>
public sealed class ReadCapacityChangeShopsQueryHandler(IBillingDelegationAccess access, ICapacityChangeQuoteStore store)
{
    public Task<ErrorOr<CapacityChangeShopPageV1>> Handle(ReadCapacityChangeShopsQuery message, CancellationToken ct)
    {
        var (proof, account, term, quote, after) = message;
        return access.ExecuteAsync<CapacityChangeShopPageV1>(proof, async (_, token) =>
            await store.PageAsync(account, term, quote, after, token) is { } page
                ? page : Errors.Billing.CapacityChangeNotFound, ct);
    }
}
