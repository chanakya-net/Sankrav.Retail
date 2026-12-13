using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Payments;

/// <summary>
/// The payment state of a checkout order, for a delegated caller who may access the order; any other caller is denied.
/// </summary>
public sealed class ReadCheckoutPaymentQueryHandler(IBillingDelegationAccess access, CheckoutPaymentStatusReader status)
{
    public Task<ErrorOr<CheckoutPaymentV1>> Handle(ReadCheckoutPaymentQuery message, CancellationToken ct)
    {
        var (proof, account, order) = message;
        return access.ExecuteAsync<CheckoutPaymentV1>(proof, async (_, token) =>
            await status.MayAccessOrderAsync(account, order, proof.ActorId, token)
                ? await status.ReadAsync(account, order, token) : Errors.Billing.AccountAccessDenied, ct);
    }
}
