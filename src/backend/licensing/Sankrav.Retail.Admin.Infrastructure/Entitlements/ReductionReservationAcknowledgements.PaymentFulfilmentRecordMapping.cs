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

    private static PaymentFulfilmentRecord CreatePaymentFulfilmentRecordForApplySuccessor(
        ReductionReservationV1 c,
        SourceRow row,
        DateTimeOffset now) =>
        new PaymentFulfilmentRecord
        {

            AccountId = c.AccountId,
            OrderId = c.OrderId,
            AttemptId = row.AttemptId,
            ManualReceiptId = row.ReceiptId,
            TermId = c.SuccessorTermId,
            PolicyVersion = PaymentFulfilmentPolicy.Version,
            FulfilledAt = now,
            PredecessorTermId = c.TermId,
            PaymentEffectiveAt = row.PaymentEffectiveAt,
            GraceDaysIncluded = row.GraceDaysIncluded,
            RenewalPolicyVersion = RenewalPolicy.Version,
        };
}
