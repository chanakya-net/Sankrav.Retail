using ErrorOr;
using Sankrav.Retail.Admin.Application.Common.Errors;

namespace Sankrav.Retail.Admin.Application.Payments;

/// <summary>Recovers the live platform Owner's own provider selection receipt, requiring recent MFA.</summary>
public sealed class RecoverPaymentProviderSelectionQueryHandler(IPaymentProviderRoutingStore store)
{
    public Task<ErrorOr<PaymentProviderSelectionReceipt>> Handle(RecoverPaymentProviderSelectionQuery message, CancellationToken ct)
    {
        var (caller, key) = message;
        return store.InAuthorityAsync<PaymentProviderSelectionReceipt>(caller, true, async (_, token) =>
            await store.OperationAsync(key, token) is { Receipt: var prior } && prior.AdminId == caller.AdminId
                ? prior : Errors.PaymentProvider.OperationMissing, ct);
    }
}
