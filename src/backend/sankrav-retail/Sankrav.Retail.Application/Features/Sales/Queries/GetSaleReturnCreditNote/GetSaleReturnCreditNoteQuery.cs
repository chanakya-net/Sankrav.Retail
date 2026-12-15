using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Features.Sales.DTOs;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Sales.Queries.GetSaleReturnCreditNote;

public sealed record GetSaleReturnCreditNoteQuery(
    Guid ShopId,
    Guid UserId,
    Guid SaleReturnId);

public sealed class GetSaleReturnCreditNoteQueryHandler(
    IUserRepository userRepository,
    IShopRepository shopRepository,
    ISaleReturnRepository saleReturnRepository)
{
#pragma warning disable CA1062 // An explicit null guard on query would change exception behavior.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<GstCreditNoteDocumentDto>> Handle(
        GetSaleReturnCreditNoteQuery query,
        CancellationToken cancellationToken)
    {
        var access = await ShopMemberAccess.LoadAsync(
            userRepository,
            shopRepository,
            query.UserId,
            query.ShopId,
            Errors.User.NotFound,
            cancellationToken);
        if (access.IsError)
        {
            return access.FirstError;
        }

        var saleReturn = await saleReturnRepository.GetCreditNoteAsync(
            query.ShopId,
            query.SaleReturnId,
            cancellationToken);
        if (saleReturn is null)
        {
            return Errors.Sale.ReturnNotFound(query.SaleReturnId);
        }

        if (saleReturn.CreditNoteDocument is null || saleReturn.CreditNoteStatus is null)
        {
            return Errors.GstCreditNote.NotFound;
        }

        return new GstCreditNoteDocumentDto(
            saleReturn.Id,
            saleReturn.ReturnNumber,
            saleReturn.CreditNoteStatus.Value,
            saleReturn.VoidedAt,
            saleReturn.VoidReason,
            saleReturn.CreditNoteDocument);
    }
#pragma warning restore CA1062
}
