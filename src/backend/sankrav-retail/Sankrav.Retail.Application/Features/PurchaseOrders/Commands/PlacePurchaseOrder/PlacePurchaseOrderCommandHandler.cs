using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.PurchaseOrders.DTOs;
using Sankrav.Retail.Application.Features.PurchaseOrders.Services;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using ErrorOr;

namespace Sankrav.Retail.Application.Features.PurchaseOrders.Commands.PlacePurchaseOrder;

public sealed class PlacePurchaseOrderCommandHandler(
    ISupplierRepository supplierRepository,
    IPurchaseOrderRepository purchaseOrderRepository,
    PurchaseOrderTrading trading)
{
#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.NewTrading)]
    public Task<ErrorOr<PurchaseOrderDetailDto>> HandleAsync(
        PlacePurchaseOrderCommand command, CancellationToken cancellationToken) =>
        trading.RunAsync(command.ActorUserId, command.ActiveShopId, command.Session,
            Errors.PurchaseOrder.UserCannotMutatePurchaseOrder, ct => StageAsync(command, ct), cancellationToken);
#pragma warning restore CA1062

    private async Task<ErrorOr<PurchaseOrder>> StageAsync(
        PlacePurchaseOrderCommand command, CancellationToken cancellationToken)
    {
        var po = await purchaseOrderRepository.GetByShopAndIdAsync(
            command.ActiveShopId,
            command.PurchaseOrderId,
            cancellationToken);

        if (po is null)
        {
            return Errors.PurchaseOrder.NotFound;
        }

        if (po.Status != PurchaseOrderStatus.Draft)
        {
            return Errors.PurchaseOrder.CannotPlaceNonDraft;
        }

        if (po.SupplierId is null)
        {
            return Errors.PurchaseOrder.SupplierRequired;
        }

        var supplier = await supplierRepository.GetByIdAsync(po.SupplierId.Value, cancellationToken);
        if (supplier is null || supplier.ShopId != command.ActiveShopId || !supplier.IsActive || supplier.IsSystem)
        {
            return Errors.PurchaseOrder.SupplierInvalidForPlacement;
        }

        if (po.Lines.Count == 0)
        {
            return Errors.PurchaseOrder.AtLeastOneLineRequired;
        }

        po.UpdateSupplierDetails(supplier.Name, po.SupplierReference);
        po.Place(po.SupplierId.Value);

        purchaseOrderRepository.Update(po);
        return po;
    }
}
