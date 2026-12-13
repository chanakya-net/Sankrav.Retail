using Sankrav.Retail.Admin.Application.Payments;
using Sankrav.Retail.Admin.Application.Status;
using Sankrav.Retail.Admin.Application.Subscriptions;
using Sankrav.Retail.Admin.Domain.ValueObjects;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Admin.Infrastructure.Restrictions;
using Sankrav.Retail.Admin.Infrastructure.Status;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Sankrav.Retail.Admin.Infrastructure.Subscriptions;

internal sealed partial class CapacityChangeQuoteStore
{

    private static CapacityChangeQuoteRecord CreateCapacityChangeQuoteRecordForSave(
        CapacityChangeQuoteV1 q,
        (Guid Actor, Guid Key, String RequestHash, Guid Replay) operation,
        PaymentProviderPin? pin,
        Int64? routingRevision)
    {
        var (actor, key, requestHash, replay) = operation;
        return new CapacityChangeQuoteRecord
        {

            AccountId = q.AccountId,
            QuoteId = q.QuoteId,
            TermId = q.TermId,
            ActorId = actor,
            OperationKey = key,
            RequestHash = requestHash,
            ReplayId = replay,
            Outcome = q.Outcome,
            Reason = q.Reason,
            SourcePlanVersionId = q.SourcePlanVersionId,
            TargetPlanVersionId = q.TargetPlanVersionId,
            PriorCapacity = q.PriorCapacity,
            TargetCapacity = q.TargetCapacity,
            PriorMemberAllowance = q.PriorMemberAllowance,
            TargetMemberAllowance = q.TargetMemberAllowance,
            ShopCount = q.ShopCount,
            ShopHash = q.ShopHash,
            SourceHash = q.SourceHash,
            PurchasedGrossPaise = q.PurchasedGrossPaise,
            TargetGrossPaise = q.TargetGrossPaise,
            DifferencePaise = q.DifferencePaise,
            AmountPaise = q.AmountPaise,
            IntervalStartsAt = q.IntervalStartsAt,
            PaidThrough = q.PaidThrough,
            TotalSeconds = q.TotalSeconds,
            RemainingSeconds = q.RemainingSeconds,
            ProrationVersion = q.ProrationVersion,
            ProviderId = pin?.ProviderId,
            ProviderAccountId = pin?.ProviderAccountId,
            ProviderEnvironment = pin?.Environment,
            ProviderConfigurationVersion = pin?.ConfigurationVersion,
            RoutingRevision = routingRevision,
            CreatedAt = q.CreatedAt,
            ExpiresAt = q.ExpiresAt,
            SnapshotHash = q.SnapshotHash,
            Snapshot = JsonSerializer.Serialize(q, Json),
        };
    }
}
