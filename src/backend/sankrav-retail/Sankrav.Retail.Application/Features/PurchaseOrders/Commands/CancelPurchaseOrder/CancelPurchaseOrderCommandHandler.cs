using Sankrav.Retail.Application.Common.Posting;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.PurchaseOrders.DTOs;
using Sankrav.Retail.Application.Features.PurchaseOrders.Services;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using ErrorOr;

namespace Sankrav.Retail.Application.Features.PurchaseOrders.Commands.CancelPurchaseOrder;

public sealed class CancelPurchaseOrderCommandHandler(
    IUserRepository userRepository,
    IPurchaseOrderRepository purchaseOrderRepository,
    IUnitOfWork unitOfWork,
    IShopLicenceFence licenceFence,
    ILiveSessionAuthority authority)
{
#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.SourceCorrection)]
    public async Task<ErrorOr<PurchaseOrderDetailDto>> HandleAsync(
        CancelPurchaseOrderCommand command,
        CancellationToken cancellationToken)
    {
        var actor = await userRepository.GetByIdWithDetailsAsync(command.ActorUserId, cancellationToken);
        if (actor is null)
        {
            return Errors.Auth.UserNotFound;
        }

        var membership = actor.ShopMemberships.FirstOrDefault(sm => sm.ShopId == command.ActiveShopId);
        if (membership is null)
        {
            return Errors.Shop.MembershipNotFound;
        }

        if (membership.Role != ShopRole.Owner && membership.Role != ShopRole.Manager)
        {
            return Errors.PurchaseOrder.UserCannotMutatePurchaseOrder;
        }

        return await PostingTransaction.RunAsync<PurchaseOrderDetailDto>(unitOfWork,
            ct => CompleteAsync(command, ct), cancellationToken);
    }
#pragma warning restore CA1062

    private async Task<ErrorOr<PurchaseOrderDetailDto>> CompleteAsync(
        CancelPurchaseOrderCommand command,
        CancellationToken cancellationToken)
    {
        var licence = await licenceFence.EnterForSessionAsync(authority, command.Session, command.ActorUserId,
            command.ActiveShopId, LicenceAction.SourceCorrection, cancellationToken);
        if (licence.IsError)
        {
            return licence.Errors;
        }

        if (licence.Value.CurrentDecision().EnforcedDenial() is { } denial)
        {
            return denial;
        }

        var po = await purchaseOrderRepository.GetReceiptDetailForUpdateAsync(
            command.ActiveShopId,
            command.PurchaseOrderId,
            cancellationToken);

        if (po is null)
        {
            return Errors.PurchaseOrder.NotFound;
        }

        if (licence.Value.CurrentDecision().ExistingSourceDenial(po.CreatedAt) is { } sourceDenial)
        {
            return sourceDenial;
        }

        if (po.Status != PurchaseOrderStatus.Placed)
        {
            return Errors.PurchaseOrder.CannotCancelInvalidStatus;
        }

        if (string.IsNullOrWhiteSpace(command.Reason))
        {
            return Errors.PurchaseOrder.CancellationReasonRequired;
        }

        if (po.Lines.Sum(l => l.ReceivedQuantity) > 0)
        {
            return Errors.PurchaseOrder.CannotCancelAfterReceipt;
        }

        po.Cancel(command.Reason);

        purchaseOrderRepository.Update(po);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return PurchaseOrderDtoMapper.ToDetail(po);
    }
}
