using ErrorOr;
using Sankrav.Retail.Application.Common.Audit;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Retail.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Security;
using Sankrav.Retail.Shared.Web.Delivery;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Data;
using System.Globalization;
using System.Text.Json;

namespace Sankrav.Retail.Infrastructure.Licensing;

internal sealed partial class MerchantCoverageExceptionReceiver
{

    private static MerchantCoverageExceptionCutoffRecord CreateMerchantCoverageExceptionCutoffRecordForDecide(
        CoverageExceptionCommandV1 c,
        DateTimeOffset now) =>
        new MerchantCoverageExceptionCutoffRecord
        {

            ExceptionId = c.ExceptionId,
            Generation = c.Generation,
            AccountId = c.AccountId,
            TermId = c.TermId,
            ShopId = c.OutgoingShopId,
            AffiliationRequestId = c.OutgoingAffiliationId,
            CutoffAt = c.PaidCutoverAt,
            DecisionEventId = c.EventId,
            RecordedAt = now,
        };
}
