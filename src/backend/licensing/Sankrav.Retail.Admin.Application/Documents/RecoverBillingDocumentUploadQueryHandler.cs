using ErrorOr;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Payments;

namespace Sankrav.Retail.Admin.Application.Documents;

/// <summary>Recovers the caller's own billing document version of an order under live payment authority.</summary>
public sealed class RecoverBillingDocumentUploadQueryHandler(IManualPaymentStore authority, IBillingDocumentStore documents)
{
    public Task<ErrorOr<BillingDocumentVersionView>> Handle(RecoverBillingDocumentUploadQuery message, CancellationToken ct)
    {
        var (caller, account, order, operationKey) = message;
        return authority.InManualScopeAsync<BillingDocumentVersionView>(caller, (account, order), true, false,
            async (_, token) =>
            {
                var saved = await documents.FindOperationAsync(account, operationKey, token);
                return saved?.View is { } view && view.UploadedBy == caller.AdminId && view.OrderId == order
                    ? view : Errors.BillingDocument.OperationNotFound;
            }, ct);
    }
}
