using Sankrav.Retail.Admin.Application.Coverage;
using Sankrav.Retail.Admin.Application.Grants;
using Sankrav.Retail.Admin.Application.Subscriptions;
using Sankrav.Retail.Admin.Domain.Policies;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Admin.Infrastructure.Grants;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Security;
using Sankrav.Retail.Shared.Web.Delivery;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace Sankrav.Retail.Admin.Infrastructure.Entitlements;

internal sealed partial class CoverageExceptionAcknowledgements
{

    private static PaidSlotHandoffRecord CreatePaidSlotHandoffRecordForRecordSlotHandoff(
        Guid handoffId,
        ApprovalContext row,
        PaidSlotHandoffFacts slot,
        (Guid? CourtesyGrantId, Guid? CourtesyTermId, DateTimeOffset? CourtesyStartsAt) courtesy,
        CoverageExceptionReceiptV1 ack,
        DateTimeOffset now)
    {
        var (courtesyGrantId, courtesyTermId, courtesyStartsAt) = courtesy;
        return new PaidSlotHandoffRecord
        {

            HandoffId = handoffId,
            ExceptionId = row.ExceptionId,
            ApprovalId = row.ApprovalId,
            Generation = row.Generation,
            AccountId = row.AccountId,
            TermId = row.TermId,
            SlotOriginShopId = slot.SlotOriginShopId,
            SlotGeneration = slot.SlotGeneration,
            OutgoingShopId = row.OutgoingShopId,
            OutgoingAffiliationId = row.OutgoingAffiliationId,
            IncomingShopId = row.IncomingShopId,
            IncomingAffiliationId = row.IncomingAffiliationId,
            PreviousStartsAt = slot.PreviousStartsAt,
            CutoverAt = row.PaidCutoverAt,
            OriginalEndsAt = row.NormalRenewalAt,
            CourtesyGrantId = courtesyGrantId,
            CourtesyTermId = courtesyTermId,
            CourtesyStartsAt = courtesyStartsAt,
            ConsumeReceiptEvent = ack.EventId,
            RecordedAt = now,
        };
    }
}
