using ErrorOr;
using Sankrav.Retail.Admin.Application.AdminIdentities;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Entitlements;
using Sankrav.Retail.Admin.Application.Grants;
using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Infrastructure.AdminIdentities;
using Sankrav.Retail.Admin.Infrastructure.Billing;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Data;

namespace Sankrav.Retail.Admin.Infrastructure.Grants;

internal sealed partial class ComplimentaryGrantStore
{

    private static ComplimentaryGrantReceiptRecord CreateComplimentaryGrantReceiptRecordForSaveCore(
        StoredComplimentaryGrant grant,
        ComplimentaryGrantFacts facts) =>
        new ComplimentaryGrantReceiptRecord
        {

            GrantId = grant.GrantId,
            AccountId = grant.AccountId,
            OperationKey = grant.OperationKey,
            AdminId = grant.AdminId,
            SessionId = grant.SessionId,
            Reason = facts.Reason,
            PayloadDigest = grant.PayloadDigest,
            SourceHash = grant.SourceHash,
            ExpectedVersion = grant.ExpectedVersion,
            RecordedAt = grant.RecordedAt,
            PaymentOrderId = facts.PaymentOrderId,
        };
}
