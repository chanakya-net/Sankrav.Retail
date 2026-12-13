using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Domain.Policies;
using Sankrav.Retail.Admin.Domain.ValueObjects;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Admin.Infrastructure.Status;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Sankrav.Retail.Admin.Infrastructure.Notifications;

internal sealed partial class NotificationEmailDeliveryStore
{

    private static NotificationEmailEventRecord CreateNotificationEmailEventRecordForRecord(
        DeliveryRow delivery,
        NotificationEmailEvent change) =>
        new NotificationEmailEventRecord
        {

            Id = Guid.NewGuid(),
            DeliveryId = delivery.Id,
            AccountId = delivery.AccountId,
            Attempt = change.Attempt,
            State = change.State,
            Reason = change.Reason,
            RecordedAt = change.RecordedAt,
        };
}
