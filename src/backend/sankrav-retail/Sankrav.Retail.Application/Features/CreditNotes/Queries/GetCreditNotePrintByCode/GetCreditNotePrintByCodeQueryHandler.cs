using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Common.Normalization;
using Sankrav.Retail.Application.Features.CreditNotes.DTOs;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.CreditNotes.Queries.GetCreditNotePrintByCode;

public sealed class GetCreditNotePrintByCodeQueryHandler(
    IUserRepository userRepository,
    IShopRepository shopRepository,
    ICreditNoteRepository creditNoteRepository,
    ISaleReturnRepository saleReturnRepository,
    ISaleRepository saleRepository)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<CreditNotePrintDto>> HandleAsync(
        GetCreditNotePrintByCodeQuery query,
        CancellationToken cancellationToken)
    {
        var access = await ShopMemberAccess.LoadAsync(
            userRepository,
            shopRepository,
            query.UserId,
            query.ActiveShopId,
            Errors.Auth.UserNotFound,
            cancellationToken);
        if (access.IsError)
        {
            return access.FirstError;
        }

        var membership = access.Value.Membership;

        if (membership.Role is not (ShopRole.Owner or ShopRole.Manager or ShopRole.Staff))
        {
            return Errors.CreditNote.UserIsNotOwnerManagerOrStaff;
        }

        var code = CreditNoteCodeNormalizer.Normalize(query.Code);
        var creditNote = await creditNoteRepository.GetByCodeAsync(
            query.ActiveShopId,
            code,
            cancellationToken);
        if (creditNote is null)
        {
            return Errors.CreditNote.CreditNoteNotFound(query.Code);
        }

        var saleReturn = await saleReturnRepository.GetByIdAsync(query.ActiveShopId, creditNote.SaleReturnId, cancellationToken);
        if (saleReturn is null)
        {
            return Errors.CreditNote.CreditNoteNotFound(query.Code);
        }

        var sale = await saleRepository.GetByIdAsync(saleReturn.SaleId, query.ActiveShopId, cancellationToken);
        if (sale is null)
        {
            return Errors.CreditNote.CreditNoteNotFound(query.Code);
        }

        return new CreditNotePrintDto(
            creditNote.Id,
            creditNote.Code,
            creditNote.Status,
            creditNote.Status is CreditNoteStatus.Active,
            creditNote.OriginalAmount,
            creditNote.AvailableBalance,
            creditNote.CreatedAt,
            creditNote.ExpiresAt,
            sale.Id,
            sale.InvoiceNumber,
            saleReturn.Id,
            saleReturn.ReturnNumber,
            string.IsNullOrWhiteSpace(sale.CustomerName) ? "Walk-in Customer" : sale.CustomerName,
            creditNote.Reason,
            membership.Role is ShopRole.Owner or ShopRole.Manager ? creditNote.VoidReason : null);
    }
#pragma warning restore CA1062
}
