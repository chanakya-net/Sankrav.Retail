using Sankrav.Retail.Application.Common.Posting;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Services.Commands.DeactivateService;

public sealed class DeactivateServiceCommandHandler(
    IUserRepository userRepository,
    IServiceRepository serviceRepository,
    IUnitOfWork unitOfWork,
    IShopLicenceFence licenceFence,
    ILiveSessionAuthority authority)
{
#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.OperationalCapacity)]
    public async Task<ErrorOr<Success>> HandleAsync(DeactivateServiceCommand command, CancellationToken cancellationToken)
    {
        var actorMembership = await userRepository.FindShopMembershipAsync(command.ActorUserId, command.ActiveShopId, cancellationToken);
        if (actorMembership.IsError)
        {
            return actorMembership.FirstError;
        }

        if (actorMembership.Value.Role is not (ShopRole.Owner or ShopRole.Manager))
        {
            return Errors.Service.UserIsNotOwnerOrManager;
        }

        return await PostingTransaction.RunAsync<Success>(unitOfWork,
            ct => EditAsync(command, ct), cancellationToken);
    }
#pragma warning restore CA1062

    private async Task<ErrorOr<Success>> EditAsync(DeactivateServiceCommand command, CancellationToken cancellationToken)
    {
        // The definition already exists. Preserve the existing edit contract and serialize suspension.
        var licence = await licenceFence.EnterForSessionAsync(authority, command.Session, command.ActorUserId,
            command.ActiveShopId, LicenceAction.OperationalCapacity, cancellationToken);
        if (licence.IsError)
        {
            return licence.Errors;
        }

        if (licence.Value.SuspensionDenial() is { } denial)
        {
            return denial;
        }

        var service = await serviceRepository.GetByIdAsync(command.ServiceId, cancellationToken);
        if (service is null || service.ShopId != command.ActiveShopId)
        {
            return Errors.Service.NotFound;
        }

        service.Deactivate(command.ActorUserId);

        serviceRepository.Update(service);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success;
    }
}
