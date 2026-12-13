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

    private static RefundApplicationRecord CreateRefundApplicationRecordForSave(
        RefundApprovalReceipt receipt) =>
        new RefundApplicationRecord
        {

            AccountId = receipt.AccountId,
            DecisionId = receipt.AccessDecisionId,
            Disposition = "Applied",
            ObservedAt = receipt.DecidedAt,
        };
}
