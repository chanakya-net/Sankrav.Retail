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

    private static BillingInvitationAuditRecord CreateBillingInvitationAuditRecordForAudit(
        Guid invitation,
        Guid account,
        (Guid Actor, Guid RequestId, DateTimeOffset At) operation,
        String action,
        Int32 revision,
        Guid? member)
    {
        var (actor, requestId, at) = operation;
        return new BillingInvitationAuditRecord
        {

            InvitationId = invitation,
            AccountId = account,
            ActorId = actor,
            RequestId = requestId,
            OccurredAt = at,
            Action = action,
            InvitationRevision = revision,
            MemberId = member,
        };
    }
}
