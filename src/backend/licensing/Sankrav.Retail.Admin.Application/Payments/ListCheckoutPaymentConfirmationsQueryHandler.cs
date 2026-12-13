using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Payments;

/// <summary>Lists the provider confirmations of an order its actor may access.</summary>
public sealed class ListCheckoutPaymentConfirmationsQueryHandler(IBillingDelegationAccess access, ICheckoutOrderStore orders,
    PaymentConfirmationReads reads)
{
    public Task<ErrorOr<PaymentConfirmationV1[]>> Handle(ListCheckoutPaymentConfirmationsQuery message, CancellationToken ct)
    {
        var (proof, account, order, after) = message;
        return access.ExecuteAsync<PaymentConfirmationV1[]>(proof, async (_, token) =>
            await orders.MayAccessOrderAsync(account, order, proof.ActorId, token)
                ? await reads.ListAsync(account, order, after, token) : Errors.Billing.AccountAccessDenied, ct);
    }
}
