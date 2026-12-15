using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Posting;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Suppliers.Commands.DeleteSupplier;

public sealed class DeleteSupplierCommandHandler(
    IUserRepository userRepository,
    ISupplierRepository supplierRepository,
    IUnitOfWork unitOfWork,
    IShopLicenceFence licenceFence,
    ILiveSessionAuthority authority)
{
#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.SourceCorrection)]
    public async Task<ErrorOr<Success>> HandleAsync(DeleteSupplierCommand command, CancellationToken cancellationToken)
    {
        var actorMembership = await userRepository.FindShopMembershipAsync(command.ActorUserId, command.ActiveShopId, cancellationToken);
        if (actorMembership.IsError)
        {
            return actorMembership.FirstError;
        }

        if (actorMembership.Value.Role != ShopRole.Owner)
        {
            return Errors.Supplier.UserIsNotOwner;
        }

        return await PostingTransaction.RunAsync<Success>(unitOfWork,
            ct => WriteAsync(command, ct), cancellationToken);
    }
#pragma warning restore CA1062

    private async Task<ErrorOr<Success>> WriteAsync(DeleteSupplierCommand command, CancellationToken cancellationToken)
    {
        var lease = await licenceFence.EnterForSessionAsync(authority, command.Session, command.ActorUserId,
            command.ActiveShopId, LicenceAction.SourceCorrection, cancellationToken);
        if (lease.IsError)
        {
            return lease.Errors;
        }

        if (lease.Value.CurrentDecision().EnforcedDenial() is { } denial)
        {
            return denial;
        }

        var supplier = await supplierRepository.GetByIdAsync(command.SupplierId, cancellationToken);
        if (supplier is null || supplier.ShopId != command.ActiveShopId)
        {
            return Errors.Supplier.SupplierNotFound;
        }

        if (supplier.IsSystem)
        {
            return Errors.Supplier.CannotModifySystemSupplier;
        }

        if (lease.Value.CurrentDecision().ExistingSourceDenial(supplier.CreatedAt) is { } sourceDenial)
        {
            return sourceDenial;
        }

        supplierRepository.Remove(supplier);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}
