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

    private static ScheduledCapacityReductionResolutionRecord CreateScheduledCapacityReductionResolutionRecordForResolveAndQueue(
        ScheduledCapacityReductionV1 s,
        (Guid Actor, Guid Key, String RequestHash, Guid Replay) operation,
        Int64 nextGen,
        String digest,
        DateTimeOffset now)
    {
        var (actor, key, requestHash, replay) = operation;
        return new ScheduledCapacityReductionResolutionRecord
        {

            AccountId = s.AccountId,
            ResolutionId = Guid.NewGuid(),
            ScheduleId = s.ScheduleId,
            ActorId = actor,
            OperationKey = key,
            RequestHash = requestHash,
            ReplayId = replay,
            Generation = nextGen,
            ObservationDigest = digest,
            RecordedAt = now,
        };
    }
}
