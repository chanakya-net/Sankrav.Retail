using Sankrav.Retail.Admin.Application.Changes;
using Sankrav.Retail.Admin.Application.Subscriptions;
using Sankrav.Retail.Admin.Domain.Policies;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Security;
using Sankrav.Retail.Shared.Web.Delivery;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Text.Json;

namespace Sankrav.Retail.Admin.Infrastructure.Subscriptions;

internal sealed partial class ScheduledCapacityReductionStore
{

    private static ScheduledCapacityReductionRecord CreateScheduledCapacityReductionRecordForSaveSchedule(
        ScheduledCapacityReductionV1 s,
        Guid actor,
        Guid key,
        String requestHash,
        Guid replay,
        Int64 expectedSourceRevision) =>
        new ScheduledCapacityReductionRecord
        {

            AccountId = s.AccountId,
            ScheduleId = s.ScheduleId,
            PreviewId = s.PreviewId,
            TermId = s.TermId,
            ActorId = actor,
            OperationKey = key,
            RequestHash = requestHash,
            ReplayId = replay,
            State = ScheduledReductionLifecycle.Scheduled,
            TargetPlanVersionId = s.TargetPlanVersionId,
            PriorCapacity = s.PriorCapacity,
            TargetCapacity = s.TargetCapacity,
            PriorMemberAllowance = s.PriorMemberAllowance,
            TargetMemberAllowance = s.TargetMemberAllowance,
            TargetMode = s.TargetMode,
            SourceShopCount = s.SourceShopCount,
            SourceShopHash = s.SourceShopHash,
            RetainedShopCount = s.RetainedShopCount,
            RetainedShopHash = s.RetainedShopHash,
            SourceHash = s.SourceHash,
            ObservationDigest = s.ObservationDigest,
            AmountPaise = s.AmountPaise,
            EffectiveAt = s.EffectiveAt,
            RenewalEndsAt = s.RenewalEndsAt,
            ExpectedSourceRevision = expectedSourceRevision,
            CreatedAt = s.CreatedAt,
            SnapshotHash = s.SnapshotHash,
            Snapshot = JsonSerializer.Serialize(s, Json),
        };
}
