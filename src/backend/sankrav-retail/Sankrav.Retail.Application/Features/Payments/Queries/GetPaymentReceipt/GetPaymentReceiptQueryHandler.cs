using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Payments.DTOs;
using Sankrav.Retail.Application.Features.Payments.Services;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Payments.Queries.GetPaymentReceipt;

public sealed class GetPaymentReceiptQueryHandler(
    IUserRepository userRepository,
    IPaymentReceiptRepository receiptRepository,
    PaymentReceiptDtoBuilder dtoBuilder)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<PaymentReceiptDto>> HandleAsync(GetPaymentReceiptQuery query, CancellationToken cancellationToken)
    {
        var authorized = await PaymentAuthorization.RequireOwnerOrManagerAsync(
            userRepository, query.ActorUserId, query.ActiveShopId, cancellationToken);
        if (authorized.IsError)
        {
            return authorized.Errors;
        }

        var receipt = await receiptRepository.GetByShopAndIdAsync(query.ActiveShopId, query.ReceiptId, cancellationToken);
        if (receipt is null)
        {
            return Errors.Payment.ReceiptNotFound;
        }

        return await dtoBuilder.BuildAsync(receipt, cancellationToken);
    }
#pragma warning restore CA1062
}
