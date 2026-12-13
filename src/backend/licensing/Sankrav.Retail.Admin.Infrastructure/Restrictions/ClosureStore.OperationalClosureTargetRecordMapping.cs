using Sankrav.Retail.Admin.Application.Restrictions;
using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Infrastructure.Billing;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Admin.Infrastructure.Entitlements;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Sankrav.Retail.Admin.Infrastructure.Restrictions;

internal sealed partial class ClosureStore
{

    private static OperationalClosureTargetRecord CreateOperationalClosureTargetRecordForPublishTarget(
        SavedClosure saved,
        ClosureTargetV1 target,
        ClosureValidatedTargetV1 consent,
        Guid publication) =>
        new OperationalClosureTargetRecord
        {

            ClosureId = saved.Id,
            AccountId = saved.AccountId,
            ShopId = target.ShopId,
            AffiliationRequestId = target.AffiliationRequestId,
            ShopName = target.ShopName,
            ConsentId = consent.ConsentId,
            WorkDigest = consent.WorkDigest,
            EventId = publication,
        };
}
