using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.BillingAccounts;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace Sankrav.Retail.Admin.Infrastructure.Billing;

internal sealed partial class BillingInvitationStore
{

    private static BillingInvitationIssueReceiptRecord CreateBillingInvitationIssueReceiptRecordForIssue(
        Guid account,
        Guid actor,
        IssueBillingInvitationV1 request,
        Byte[] hash) =>
        new BillingInvitationIssueReceiptRecord
        {

            AccountId = account,
            ActorId = actor,
            OperationKey = request.OperationKey,
            RequestHash = hash,
        };
}
