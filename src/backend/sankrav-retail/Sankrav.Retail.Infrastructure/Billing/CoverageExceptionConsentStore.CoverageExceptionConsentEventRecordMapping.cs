using ErrorOr;
using Sankrav.Retail.Application.Features.Billing;
using static Sankrav.Retail.Infrastructure.Billing.ShopAffiliationConsentStore;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Retail.Infrastructure.Data.Records;
using Sankrav.Retail.Infrastructure.Licensing;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Security;
using Sankrav.Retail.Shared.Web.Delivery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Owner = Sankrav.Retail.Infrastructure.Billing.ShopAffiliationConsentStore.LiveOwner;
using System.Text.Json;

namespace Sankrav.Retail.Infrastructure.Billing;

internal sealed partial class CoverageExceptionConsentStore
{

    private static CoverageExceptionConsentEventRecord CreateCoverageExceptionConsentEventRecordForSave(
        Guid id,
        CoverageReplacementExceptionV1 row,
        (string Leg, Guid ShopId, Guid AffiliationId) target,
        LiveOwner owner,
        (string Kind, Guid Key, DateTimeOffset Now) decision,
        Seats seats) =>
        new CoverageExceptionConsentEventRecord
        {

            Id = id,
            ShopId = target.ShopId,
            AccountId = row.AccountId,
            ExceptionId = row.ExceptionId,
            ProposalRevision = row.ProposalRevision,
            TermsDigest = row.TermsDigest,
            Leg = target.Leg,
            AffiliationRequestId = target.AffiliationId,
            TermId = row.TermId,
            ActorId = owner.ActorId,
            MembershipId = owner.MembershipId,
            AuthorityVersion = owner.Version,
            OperationKey = decision.Key,
            Kind = decision.Kind,
            RecordedAt = decision.Now,
            ExpiresAt = row.ExpiresAt,
            RequestedEarlyStartAt = row.RequestedEarlyStartAt,
            PaidCutoverAt = row.PaidCutoverAt,
            NormalRenewalAt = row.NormalRenewalAt,
            OverlapDisposition = row.OverlapDisposition,
            MemberAllowance = row.MemberAllowance,
            ActiveMembers = (decision.Kind == "Accepted" ? (int?)seats.ActiveMembers : null),
            SeatHash = (decision.Kind == "Accepted" ? seats.SeatHash : null),
        };
}
