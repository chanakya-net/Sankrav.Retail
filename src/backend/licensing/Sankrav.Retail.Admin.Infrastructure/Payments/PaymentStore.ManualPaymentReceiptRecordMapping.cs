using ErrorOr;
using Sankrav.Retail.Admin.Application.AdminIdentities;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Entitlements;
using Sankrav.Retail.Admin.Application.Payments;
using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Domain.Policies;
using Sankrav.Retail.Admin.Domain.ValueObjects;
using Sankrav.Retail.Admin.Infrastructure.AdminIdentities;
using Sankrav.Retail.Admin.Infrastructure.Billing;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Admin.Infrastructure.Entitlements;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Sankrav.Retail.Admin.Infrastructure.Payments;

internal sealed partial class PaymentStore
{

    private static ManualPaymentReceiptRecord CreateManualPaymentReceiptRecordForSaveManual(
        ManualPaymentReceipt receipt,
        (Guid Account, Guid Order) target,
        AdminSessionCaller caller,
        String protectedPayload,
        String digest,
        ConfirmManualPayment command)
    {
        var (account, order) = target;
        return new ManualPaymentReceiptRecord
        {

            ReceiptId = receipt.ReceiptId,
            AccountId = account,
            OrderId = order,
            OperationKey = receipt.OperationKey,
            AdminId = caller.AdminId,
            SessionId = caller.SessionId,
            MfaVerifiedAt = receipt.MfaVerifiedAt,
            ReceivedAt = receipt.ReceivedAt,
            VerifiedAt = receipt.VerifiedAt,
            AmountPaise = receipt.AmountPaise,
            Currency = receipt.Currency,
            ReceivingAccountId = receipt.ReceivingAccountId,
            ConfigurationVersion = receipt.ConfigurationVersion,
            EvidencePolicyVersion = receipt.EvidencePolicyVersion,
            Environment = receipt.Environment,
            ReviewReason = receipt.ReviewReason,
            TermId = receipt.TermId,
            ProtectedPayload = protectedPayload,
            ReferenceDigest = digest,
            QuoteRevision = command.ExpectedRevision,
            SnapshotHash = command.SnapshotHash,
        };
    }
}
