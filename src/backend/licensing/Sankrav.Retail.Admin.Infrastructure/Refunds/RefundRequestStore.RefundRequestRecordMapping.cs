using Sankrav.Retail.Admin.Application.Refunds;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Admin.Infrastructure.Refunds;

internal sealed partial class RefundRequestStore
{

    private static RefundRequestRecord CreateRefundRequestRecordForSave(
        RefundRequestV1 request,
        RefundablePayment payment,
        Guid actor,
        Guid operationKey,
        String requestHash,
        Guid replay) =>
        new RefundRequestRecord
        {

            AccountId = request.AccountId,
            RefundRequestId = request.RefundRequestId,
            OrderId = request.OrderId,
            ConfirmationId = request.ConfirmationId,
            AttemptId = payment.AttemptId,
            ManualReceiptId = payment.ManualReceiptId,
            ActorId = actor,
            OperationKey = operationKey,
            RequestHash = requestHash,
            ReplayId = replay,
            ProviderId = payment.ProviderId,
            ProviderAccountId = payment.ProviderAccountId,
            Environment = payment.Environment,
            ConfigurationVersion = payment.ConfigurationVersion,
            PaymentAmountPaise = request.PaymentAmountPaise,
            AmountPaise = request.AmountPaise,
            Currency = request.Currency,
            Reason = request.Reason,
            RequestedAt = request.RequestedAt,
        };
}
