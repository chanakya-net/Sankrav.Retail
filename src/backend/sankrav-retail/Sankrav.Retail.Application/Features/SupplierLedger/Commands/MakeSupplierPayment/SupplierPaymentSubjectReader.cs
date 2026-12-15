using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.SupplierLedger.Commands.MakeSupplierPayment;

public sealed class SupplierPaymentSubjectReader(
    IUserRepository userRepository,
    ISupplierRepository supplierRepository,
    IBankAccountRepository bankAccountRepository)
{
    internal async Task<ErrorOr<Success>> CheckAsync(
        MakeSupplierPaymentCommand command,
        CancellationToken cancellationToken)
    {
        var actorMembership = await userRepository.FindActiveShopMembershipAsync(
            command.ActorUserId,
            command.ActiveShopId,
            cancellationToken);
        if (actorMembership.IsError)
        {
            return actorMembership.FirstError;
        }

        if (actorMembership.Value.Role is not (ShopRole.Owner or ShopRole.Manager))
        {
            return Errors.Supplier.UserIsNotOwnerOrManager;
        }

        var supplier = await supplierRepository.GetByIdAsync(command.SupplierId, cancellationToken);
        if (supplier is null || supplier.ShopId != command.ActiveShopId)
        {
            return Errors.Supplier.SupplierNotFound;
        }

        if (command.BankAccountId is { } bankAccountId)
        {
            var bankAccount = await bankAccountRepository.GetByIdAsync(bankAccountId, cancellationToken);
            if (bankAccount is null || bankAccount.ShopId != command.ActiveShopId)
            {
                return Errors.Payment.BankAccountNotFound;
            }
        }

        return Result.Success;
    }
}
