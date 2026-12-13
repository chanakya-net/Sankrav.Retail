using ErrorOr;
using Sankrav.Retail.Admin.Application.AdminIdentities;
using Sankrav.Retail.Admin.Application.Changes;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Coverage;
using Sankrav.Retail.Admin.Application.Subscriptions;
using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Infrastructure.AdminIdentities;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Security;
using Sankrav.Retail.Shared.Web.Delivery;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using System.Data;
using System.Text.Json;

namespace Sankrav.Retail.Admin.Infrastructure.Billing;

internal sealed partial class CoverageReplacementExceptionStore
{

    private static CoverageReplacementExceptionApprovalRecord CreateApprovalRecord(
        (Guid ApprovalId, Guid ExceptionId, Guid Account) identity,
        (AdminCoverageExceptionPreviewV1 Preview, Int64 Generation) proposal,
        (AdminSessionCaller Caller, DateTimeOffset MfaVerifiedAt, DateTimeOffset AuthorizedAt, DateTimeOffset DecidedAt) authority,
        (ApproveCoverageReplacementRequestV1 Request, String PayloadDigest, String NormalizedReason) submission,
        (Guid PrepareEventId, DateTimeOffset ExpiresAt) preparation)
    {
        var (approvalId, exceptionId, account) = identity;
        var (preview, generation) = proposal;
        var (caller, mfaVerifiedAt, authorizedAt, decidedAt) = authority;
        var (request, payloadDigest, normalizedReason) = submission;
        var (prepareEventId, expiresAt) = preparation;
        return new CoverageReplacementExceptionApprovalRecord
        {

            ApprovalId = approvalId,
            ExceptionId = exceptionId,
            AccountId = account,
            TermId = preview.TermId,
            Generation = generation,
            AdminId = caller.AdminId,
            SessionId = caller.SessionId,
            MfaVerifiedAt = mfaVerifiedAt,
            AuthorizedAt = authorizedAt,
            DecidedAt = decidedAt,
            OperationKey = request.OperationKey,
            PayloadDigest = payloadDigest,
            ExpectedProposalRevision = request.ExpectedProposalRevision,
            ExpectedSourceHash = request.ExpectedSourceHash,
            ExpectedTermsDigest = request.ExpectedTermsDigest,
            ExpectedGrantVersion = request.ExpectedGrantVersion,
            Disposition = request.Disposition,
            Reason = normalizedReason,
            PrepareEvent = prepareEventId,
            PrepareExpiresAt = expiresAt,
            State = "Preparing",
        };
    }
}
