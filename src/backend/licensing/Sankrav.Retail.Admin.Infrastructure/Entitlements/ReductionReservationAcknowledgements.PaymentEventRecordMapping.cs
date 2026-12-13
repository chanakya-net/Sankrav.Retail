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

    private static PaymentEventRecord CreatePaymentEventRecordForApplySuccessor(
        ReductionReservationV1 c,
        Guid attemptId,
        DateTimeOffset now) =>
        new PaymentEventRecord
        {

            EventId = Guid.NewGuid(),
            AccountId = c.AccountId,
            AttemptId = attemptId,
            OrderId = c.OrderId,
            Kind = PaymentEventKinds.OrderFulfilled,
            RecordedAt = now,
        };
}
