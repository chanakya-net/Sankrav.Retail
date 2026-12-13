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

    private static OperationalClosureRecord CreateOperationalClosureRecordForSave(
        SavedClosure saved) =>
        new OperationalClosureRecord
        {

            Id = saved.Id,
            AccountId = saved.AccountId,
            ActorId = saved.ActorId,
            ShopId = saved.ShopId,
            OperationKey = saved.OperationKey,
            RequestDigest = saved.RequestDigest,
            FinancialTreatment = ShopClosuresV1.FinancialTreatment,
            RecordedAt = saved.RecordedAt,
        };
}
