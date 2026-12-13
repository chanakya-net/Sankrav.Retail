using Sankrav.Retail.Admin.Application.Payments;
using Sankrav.Retail.Admin.Application.Subscriptions;
using Sankrav.Retail.Admin.Domain.Policies;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Admin.Infrastructure.Payments;
using Sankrav.Retail.Admin.Infrastructure.Subscriptions;
using Sankrav.Retail.Shared.Contracts.V1;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace Sankrav.Retail.Admin.Infrastructure.Entitlements;

internal sealed partial class ReductionReservationAcknowledgements
{

    private static SubscriptionCoverageTermRecord CreateSubscriptionCoverageTermRecordForApplySuccessor(
        ReductionReservationV1 c,
        SourceRow row) =>
        new SubscriptionCoverageTermRecord
        {

            TermId = c.SuccessorTermId,
            AccountId = c.AccountId,
            Mode = row.TargetMode,
            Capacity = row.TargetCapacity,
            StartsAt = c.PriorPaidThrough,
            EndsAt = c.SuccessorEndsAt,
        };
}
