using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Payments;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Documents;

/// <summary>Lists the invoice versions of an order its actor may access, newest first.</summary>
public sealed class ListCustomerBillingDocumentsQueryHandler(IBillingDelegationAccess access, ICheckoutOrderStore orders,
    IBillingDocumentStore documents)
{
    public Task<ErrorOr<BillingDocumentListV1>> Handle(ListCustomerBillingDocumentsQuery message, CancellationToken ct)
    {
        var (proof, account, order, beforeVersion) = message;
        return access.ExecuteAsync<BillingDocumentListV1>(proof, async (_, token) =>
            await orders.MayAccessOrderAsync(account, order, proof.ActorId, token)
                ? await ReadListAsync(account, order, beforeVersion, token) : Errors.Billing.AccountAccessDenied, ct);
    }

    private async Task<ErrorOr<BillingDocumentListV1>> ReadListAsync(Guid account, Guid order, int? beforeVersion,
        CancellationToken ct)
    {
        if (beforeVersion is <= 1)
        {
            return Errors.BillingDocument.VersionCursorInvalid;
        }

        if (await orders.FindAsync(account, order, false, ct) is null)
        {
            return Errors.Billing.DocumentNotFound;
        }

        var rows = await documents.ListAsync(account, order, beforeVersion, BillingDocumentsV1.PageSize, ct);
        var mapped = rows.Select(ToContract).ToArray();
        return new BillingDocumentListV1(account, order, mapped);
    }

    private static BillingDocumentV1 ToContract(BillingDocumentVersionView view) => new(
        view.AccountId, view.OrderId, view.DocumentId, view.VersionId, view.Version, view.SupersedesVersionId,
        view.Kind, view.MediaType, view.ByteLength, view.Sha256, view.IssuerName, view.IssuerReference,
        view.IssuedOn, view.UploadedAt);
}
