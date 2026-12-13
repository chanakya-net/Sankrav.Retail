using ErrorOr;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Application.Features.Billing;

public interface IMerchantBillingChanges
{
    Task<ErrorOr<BillingChangeStampsV1>> ReadStampsAsync(MerchantBillingCaller caller, Guid? account, CancellationToken ct);
}
