using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>Reads an affiliation request for the shop's owner under the verified actor-scoped delegation.</summary>
public sealed class ReadShopAffiliationForOwnerQueryHandler(IBillingDelegationAccess access, IShopAffiliationStore store)
{
    public Task<ErrorOr<ShopAffiliationRequestV1>> Handle(ReadShopAffiliationForOwnerQuery message, CancellationToken ct)
    {
        var (delegation, account, shop, request) = message;
        return access.ExecuteAsync<ShopAffiliationRequestV1>(
            delegation, (_, token) => store.ReadForOwnerAsync(account, shop, request, token), ct);
    }
}
