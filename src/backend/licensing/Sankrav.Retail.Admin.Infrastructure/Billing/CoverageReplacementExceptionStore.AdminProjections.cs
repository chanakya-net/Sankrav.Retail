using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Shared.Web.Persistence;
using System.Data;
using System.Text.Json;
using ErrorOr;
using Sankrav.Retail.Admin.Application.AdminIdentities;
using Sankrav.Retail.Admin.Application.Changes;
using Sankrav.Retail.Admin.Application.Coverage;
using Sankrav.Retail.Admin.Application.Subscriptions;
using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Infrastructure.AdminIdentities;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Security;
using Sankrav.Retail.Shared.Web.Delivery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Sankrav.Retail.Admin.Infrastructure.Billing;

internal sealed partial class CoverageReplacementExceptionStore
{

    private IQueryable<ExceptionDetailRow> AdminDetailRows(Guid account, Guid exceptionId, DateTimeOffset now) =>
        (
        from e in db.Set<Sankrav.Retail.Admin.Infrastructure.Data.Records.CoverageReplacementExceptionRecord>()
        .AsNoTracking()
        where ((e.AccountId == account)
            && (e.ExceptionId == exceptionId))
        select new ExceptionDetailRow(
            e.ExceptionId,
            e.AccountId,
            e.TermId,
            (long)e.ProposalRevision,
            e.TermsDigest,
            e.OutgoingShopId,
            e.OutgoingShopName,
            e.OutgoingAffiliationId,
            e.IncomingShopId,
            e.IncomingShopName,
            e.IncomingAffiliationId,
            (int)e.Capacity,
            (int)e.MemberAllowance,
            e.NormalRenewalAt,
            e.RequestedEarlyStartAt,
            e.PaidCutoverAt,
            e.OverlapDisposition,
            (DateTimeOffset?)e.ObservedPermitDeadline,
            e.ObservedAt,
            (DateTimeOffset?)e.LastContactAt,
            (DateTimeOffset?)e.LastSynchronizedAt,
            (int)e.ObservedPermitCount,
            e.RequestReason,
            e.ExpiresAt,
            e.RequesterId,
            (int)e.RequesterRevision,
            e.State,
            e.Reason,
            (Guid?)e.OutgoingConsentEvent,
            (Guid?)e.OutgoingRevokeEvent,
            (Guid?)e.OutgoingActorId,
            (long?)e.OutgoingAuthorityVersion,
            (int?)e.OutgoingActiveMembers,
            e.OutgoingSeatHash,
            (DateTimeOffset?)e.OutgoingConsentedAt,
            (Guid?)e.IncomingConsentEvent,
            (Guid?)e.IncomingRevokeEvent,
            (Guid?)e.IncomingActorId,
            (long?)e.IncomingAuthorityVersion,
            (int?)e.IncomingActiveMembers,
            e.IncomingSeatHash,
            (DateTimeOffset?)e.IncomingConsentedAt,
            (bool)LicensingDbContext.CoverageExceptionOwnerCurrentValue(e.AccountId, e.ExceptionId)!,
            (bool)LicensingDbContext.CoverageExceptionStaleValue(e.ExceptionId, now)!));
}
