using ErrorOr;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Entitlements;
using Sankrav.Retail.Admin.Application.Trials;
using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Infrastructure.Billing;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Sankrav.Retail.Admin.Infrastructure.Trials;

internal sealed partial class TrialStore
{

    private static TrialHistoryRecord CreateTrialHistoryRecordForInsertTrial(TrialHistory trial) =>
        new TrialHistoryRecord
        {

            ShopId = trial.ShopId,
            AccountId = trial.AccountId,
            TermId = trial.TermId,
            EventId = trial.EventId,
            OperationKey = trial.OperationKey,
            ActorId = trial.ActorId,
            MembershipId = trial.MembershipId,
            AuthorityVersion = trial.AuthorityVersion,
            PolicyId = trial.PolicyId,
            PolicyRevision = trial.PolicyRevision,
            TermsVersion = trial.TermsVersion,
            MemberCap = trial.MemberCap,
            AccountTrialCap = trial.AccountTrialCap,
            ActiveMembers = trial.ActiveMembers,
            StartsAt = trial.StartsAt,
            EndsAt = trial.EndsAt,
            AppliedAt = trial.AppliedAt,
            ConsentDigest = trial.ConsentDigest,
            DevelopmentFixture = trial.DevelopmentFixture,
            ComputationVersion = TrialHistory.ComputationVersion,
        };
}
