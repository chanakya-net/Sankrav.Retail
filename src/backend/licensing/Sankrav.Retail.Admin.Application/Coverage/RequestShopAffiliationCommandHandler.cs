using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>Records an explicit shop affiliation request for the account under the verified delegation.</summary>
public sealed class RequestShopAffiliationCommandHandler(IBillingDelegationAccess access, IShopAffiliationStore store)
{
    public Task<ErrorOr<ShopAffiliationRequestV1>> Handle(RequestShopAffiliationCommand message, CancellationToken ct)
    {
        var (delegation, account, request) = message;
        return access.ExecuteAsync<ShopAffiliationRequestV1>(delegation, (scope, token) => ShopAffiliationPolicy.IsExplicit(request)
            ? store.RequestAsync(account, scope.ActorId, request, token)
            : Task.FromResult<ErrorOr<ShopAffiliationRequestV1>>(Errors.Billing.AffiliationInvalid), ct);
    }
}
