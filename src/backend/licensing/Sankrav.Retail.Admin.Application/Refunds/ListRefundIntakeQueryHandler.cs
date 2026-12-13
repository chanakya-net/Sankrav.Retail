using ErrorOr;
using Sankrav.Retail.Admin.Application.Payments;

namespace Sankrav.Retail.Admin.Application.Refunds;

/// <summary>Reads an account's refund request intake under live payment authority.</summary>
public sealed class ListRefundIntakeQueryHandler(IManualPaymentStore admins, IRefundRequestStore store)
{
    public Task<ErrorOr<RefundIntakePage>> Handle(ListRefundIntakeQuery message, CancellationToken ct)
    {
        var (caller, account, after, request) = message;
        return admins.InManualScopeAsync<RefundIntakePage>(caller, (account, Guid.Empty), recentMfa: false, lockAccount: false,
            async (_, token) => await store.IntakeAsync(account, after, token, request), ct);
    }
}
