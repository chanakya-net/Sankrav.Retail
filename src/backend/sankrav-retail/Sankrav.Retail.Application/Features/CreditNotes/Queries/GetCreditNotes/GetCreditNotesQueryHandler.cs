using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.CreditNotes.DTOs;
using Sankrav.Retail.Application.Features.Expenses.DTOs;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.CreditNotes.Queries.GetCreditNotes;

public sealed class GetCreditNotesQueryHandler(
    IUserRepository userRepository,
    IShopRepository shopRepository,
    ICreditNoteRepository creditNoteRepository)
{
    private const int DefaultPageSize = 20;
    private const int MaxPageSize = 100;

#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<PaginatedList<CreditNoteListItemDto>>> Handle(
        GetCreditNotesQuery query,
        CancellationToken cancellationToken)
    {
        var access = await ShopMemberAccess.LoadAsync(
            userRepository,
            shopRepository,
            query.UserId,
            query.ShopId,
            Errors.Auth.UserNotFound,
            cancellationToken);
        if (access.IsError)
        {
            return access.FirstError;
        }

        var pageNumber = query.PageNumber <= 0 ? 1 : query.PageNumber;
        var pageSize = query.PageSize <= 0 ? DefaultPageSize : Math.Min(query.PageSize, MaxPageSize);

        var (rows, totalCount) = await creditNoteRepository.GetPagedAsync(
            query.ShopId,
            query.SearchTerm,
            query.Status,
            pageNumber,
            pageSize,
            cancellationToken);

        var dtos = rows.Select(r => new CreditNoteListItemDto(
            r.CreditNoteId,
            r.Code,
            ComputeStatus(r),
            r.OriginalAmount,
            r.AvailableBalance,
            r.ExpiresAt,
            r.CreatedAt,
            r.SaleReturnId,
            r.ReturnNumber,
            r.SaleId,
            r.InvoiceNumber,
            r.CustomerName)).ToList();

        return new PaginatedList<CreditNoteListItemDto>(dtos, totalCount, pageNumber, pageSize);
    }
#pragma warning restore CA1062

    private static CreditNoteStatus ComputeStatus(CreditNoteListRow row)
    {
        if (row.IsVoided)
        {
            return CreditNoteStatus.Voided;
        }

        if (row.AvailableBalance == 0m)
        {
            return CreditNoteStatus.FullyRedeemed;
        }

        if (row.ExpiresAt.HasValue && row.ExpiresAt.Value < DateTimeOffset.UtcNow)
        {
            return CreditNoteStatus.Expired;
        }

        return CreditNoteStatus.Active;
    }
}
