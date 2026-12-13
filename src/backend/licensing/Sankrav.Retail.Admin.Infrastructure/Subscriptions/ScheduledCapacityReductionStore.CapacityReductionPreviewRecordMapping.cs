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

    private static CapacityReductionPreviewRecord CreateCapacityReductionPreviewRecordForSavePreview(
        CapacityReductionPreviewV1 p,
        Guid actor,
        Guid key,
        String requestHash,
        Guid replay) =>
        new CapacityReductionPreviewRecord
        {

            AccountId = p.AccountId,
            PreviewId = p.PreviewId,
            TermId = p.TermId,
            ActorId = actor,
            OperationKey = key,
            RequestHash = requestHash,
            ReplayId = replay,
            SourcePlanVersionId = p.SourcePlanVersionId,
            TargetPlanVersionId = p.TargetPlanVersionId,
            PriorCapacity = p.PriorCapacity,
            TargetCapacity = p.TargetCapacity,
            PriorMemberAllowance = p.PriorMemberAllowance,
            TargetMemberAllowance = p.TargetMemberAllowance,
            TargetMode = p.TargetMode,
            SourceShopCount = p.SourceShopCount,
            SourceShopHash = p.SourceShopHash,
            SourceHash = p.SourceHash,
            ObservationDigest = p.ObservationDigest,
            AmountPaise = p.AmountPaise,
            CurrentStartsAt = p.CurrentStartsAt,
            CurrentPaidThrough = p.CurrentPaidThrough,
            RenewalEndsAt = p.RenewalEndsAt,
            CreatedAt = p.CreatedAt,
            ExpiresAt = p.ExpiresAt,
            SnapshotHash = p.SnapshotHash,
            Snapshot = JsonSerializer.Serialize(p, Json),
        };
}
