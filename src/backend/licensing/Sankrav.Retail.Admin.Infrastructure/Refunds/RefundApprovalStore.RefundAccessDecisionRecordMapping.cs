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

    private static RefundAccessDecisionRecord CreateRefundAccessDecisionRecordForSave(
        RefundApprovalReceipt receipt,
        RefundAccessImpact access,
        NewRefundApproval approval) =>
        new RefundAccessDecisionRecord
        {

            AccountId = receipt.AccountId,
            DecisionId = receipt.AccessDecisionId,
            ApprovalId = receipt.ApprovalId,
            RefundRequestId = receipt.RefundRequestId,
            Treatment = access.Treatment,
            TermId = access.TermId,
            TermRevision = approval.TermRevision,
            EffectiveAt = access.EffectiveAt,
            PreviousPaidThrough = access.PreviousPaidThrough,
            PreviousAccessEndsAt = access.PreviousAccessEndsAt,
            NewPaidThrough = access.NewPaidThrough,
            NewAccessEndsAt = access.NewAccessEndsAt,
            ShopCount = access.Shops.Length,
            Shops = JsonSerializer.Serialize(access.Shops, Json),
            DecidedAt = receipt.DecidedAt,
        };
}
