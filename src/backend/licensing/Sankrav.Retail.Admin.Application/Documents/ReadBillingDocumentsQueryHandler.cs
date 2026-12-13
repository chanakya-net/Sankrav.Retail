using ErrorOr;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Payments;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Documents;

/// <summary>Lists an accepted order's billing document versions under live payment authority.</summary>
public sealed class ReadBillingDocumentsQueryHandler(IManualPaymentStore authority, ICheckoutOrderStore orders,
    IBillingDocumentStore documents)
{
    public Task<ErrorOr<BillingDocumentList>> Handle(ReadBillingDocumentsQuery message, CancellationToken ct)
    {
        var (caller, account, order, beforeVersion) = message;
        return authority.InManualScopeAsync<BillingDocumentList>(caller, (account, order), false, false, async (_, token) =>
        {
            if (beforeVersion is <= 1)
            {
                return Errors.BillingDocument.Invalid;
            }

            var accepted = await BillingDocumentRules.AcceptedOrderAsync(orders, account, order, token);
            if (accepted is null)
            {
                return Errors.BillingDocument.OrderNotFound;
            }

            return new BillingDocumentList(account, order, accepted,
                await documents.CountConfirmationsAsync(account, order, token),
                await documents.ListAsync(account, order, beforeVersion, BillingDocumentsV1.PageSize, token));
        }, ct);
    }
}
