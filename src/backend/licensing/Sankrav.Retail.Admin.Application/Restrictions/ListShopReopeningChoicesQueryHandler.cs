using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Restrictions;

/// <summary>The open closures of a shop that its owner, under the named affiliation, may ask to reopen.</summary>
public sealed class ListShopReopeningChoicesQueryHandler(IBillingDelegationAccess access, IClosureStore store)
{
    public Task<ErrorOr<ReopeningChoiceV1[]>> Handle(ListShopReopeningChoicesQuery message, CancellationToken ct)
    {
        var (proof, shop, request) = message;
        return access.ExecuteAsync<ReopeningChoiceV1[]>(proof, async (scope, token) =>
        {
            await scope.UseAccountAsync(request.AccountId, token);
            return await store.OpenReopeningsAsync(request.AccountId, shop, request.AffiliationId, token);
        }, ct);
    }
}
