using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.Status;
using Sankrav.Retail.Admin.Application.Subscriptions;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Admin.Infrastructure.Status;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Admin.Infrastructure.Subscriptions;

internal sealed partial class ScheduledSubscriptionChangeStore
{

    private static ScheduledSubscriptionChangeRecord CreateScheduledSubscriptionChangeRecordForAppend(
        Guid change,
        TermFactsRow row,
        Int64 revision,
        DateTimeOffset at,
        CancellationSource source) =>
        new ScheduledSubscriptionChangeRecord
        {

            ChangeId = change,
            AccountId = row.AccountId,
            TermId = row.TermId,
            Revision = revision,
            Kind = CancellationReceipt.ScheduleKind,
            EffectiveAt = row.EndsAt,
            RecordedAt = at,
            PolicyVersion = SubscriptionCancellationsV1.Policy,
            ShopCount = source.Shops.Length,
            ShopHash = source.ShopHash,
        };
}
