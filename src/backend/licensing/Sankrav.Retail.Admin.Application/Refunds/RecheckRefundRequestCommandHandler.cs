using ErrorOr;
using Sankrav.Retail.Admin.Application.BillingAccounts;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Payments;

namespace Sankrav.Retail.Admin.Application.Refunds;

/// <summary>Schedules a provider lookup of one refund request under live payment authority and recent MFA.</summary>
public sealed class RecheckRefundRequestCommandHandler(IManualPaymentStore admins, IRefundRequestStore store,
    RefundApprovalClocks clocks)
{
    public Task<ErrorOr<bool>> Handle(RecheckRefundRequestCommand message, CancellationToken ct)
    {
        var (caller, account, request, simulated) = message;
        return admins.InManualScopeAsync<bool>(caller, (account, Guid.Empty), recentMfa: true, lockAccount: true,
            async (_, token) => await store.ScheduleLookupAsync(account, request,
                BillingAccountRules.StorageInstant(clocks.Lifecycle.GetUtcNow()), simulated, token)
                ? true : Errors.Refund.RequestNotFound, ct);
    }
}
