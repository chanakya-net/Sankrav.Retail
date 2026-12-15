using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Sales.Queries.GetSaleByReturnNumber;

public sealed class GetSaleByReturnNumberQueryHandler(
    IUserRepository userRepository,
    IShopRepository shopRepository,
    ISaleReturnRepository saleReturnRepository)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<Guid>> Handle(
        GetSaleByReturnNumberQuery query,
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

        var saleReturn = await saleReturnRepository.GetByReturnNumberAsync(
            query.ShopId,
            query.ReturnNumber.Trim(),
            cancellationToken);

        return saleReturn is null
            ? Error.NotFound("SaleReturn.NotFound", $"Sale return '{query.ReturnNumber}' was not found.")
            : saleReturn.SaleId;
    }
#pragma warning restore CA1062
}
