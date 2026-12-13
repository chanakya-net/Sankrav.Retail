using ErrorOr;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Posting;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.Inventory.Services;
using Sankrav.Retail.Application.Features.PurchaseOrders.DTOs;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.PurchaseOrders.Services;

public sealed class PurchaseOrderTrading(
    StockIntakeAccess access,
    IUnitOfWork unitOfWork,
    IItemRepository itemRepository)
{
    public async Task<ErrorOr<PurchaseOrderDetailDto>> RunAsync(
        Guid actor, Guid shop, SessionClaims? session, Error roleRefusal,
        Func<CancellationToken, Task<ErrorOr<PurchaseOrder>>> stage, CancellationToken ct)
    {
        if (await access.CheckAuthorityAsync(actor, shop, session, ct, roleRefusal) is { } denied)
        {
            return denied;
        }

        return await PostingTransaction.RunAsync<PurchaseOrderDetailDto>(unitOfWork, async token =>
        {
            var lease = await access.EnterAsync(actor, shop, session, token, roleRefusal);
            if (lease.IsError)
            {
                return lease.Errors;
            }

            var order = await stage(token);
            if (order.IsError)
            {
                return order.Errors;
            }

            if (await access.CheckWriteAsync(actor, shop, session, lease.Value, token, roleRefusal) is { } beforeSave)
            {
                return beforeSave;
            }

            await unitOfWork.SaveChangesAsync(token);
            if (await access.CheckWriteAsync(actor, shop, session, lease.Value, token, roleRefusal) is { } afterSave)
            {
                return afterSave;
            }

            var itemsById = await PurchaseOrderDtoMapper.LoadLineItemsAsync(
                itemRepository,
                shop,
                order.Value,
                token);
            return PurchaseOrderDtoMapper.ToDetail(order.Value, itemsById);
        }, ct);
    }
}
