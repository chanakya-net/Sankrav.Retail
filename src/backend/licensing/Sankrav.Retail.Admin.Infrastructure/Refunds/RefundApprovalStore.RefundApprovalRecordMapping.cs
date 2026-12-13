using Sankrav.Retail.Admin.Application.Refunds;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Admin.Infrastructure.Status;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Sankrav.Retail.Admin.Infrastructure.Refunds;

internal sealed partial class RefundApprovalStore
{

    private static RefundApprovalRecord CreateRefundApprovalRecordForSave(
        RefundApprovalReceipt receipt,
        RefundApprovalSource source,
        NewRefundApproval approval) =>
        new RefundApprovalRecord
        {

            AccountId = receipt.AccountId,
            ApprovalId = receipt.ApprovalId,
            ReservationId = receipt.ReservationId,
            RefundRequestId = receipt.RefundRequestId,
            OrderId = receipt.OrderId,
            ConfirmationId = receipt.ConfirmationId,
            AttemptId = source.AttemptId,
            ManualReceiptId = source.ManualReceiptId,
            OperationKey = receipt.OperationKey,
            PayloadHash = approval.PayloadHash,
            ImpactDigest = approval.ImpactDigest,
            AdminId = receipt.AdminId,
            SessionId = approval.SessionId,
            MfaVerifiedAt = receipt.MfaVerifiedAt,
            AuthorizedAt = approval.AuthorizedAt,
            DecidedAt = receipt.DecidedAt,
            ProviderId = source.ProviderId,
            ProviderAccountId = source.ProviderAccountId,
            Environment = source.Environment,
            ConfigurationVersion = source.ConfigurationVersion,
            RefundPolicyVersion = source.RefundPolicyVersion,
            PaymentAmountPaise = receipt.VerifiedAmountPaise,
            RequestedAmountPaise = receipt.RequestedAmountPaise,
            AmountPaise = receipt.ApprovedAmountPaise,
            RemainingBeforePaise = receipt.RemainingBeforePaise,
            RemainingAfterPaise = receipt.RemainingAfterPaise,
            ReceiptRevision = receipt.ReceiptVersion,
            Currency = receipt.Currency,
            Reason = receipt.Reason,
        };
}
