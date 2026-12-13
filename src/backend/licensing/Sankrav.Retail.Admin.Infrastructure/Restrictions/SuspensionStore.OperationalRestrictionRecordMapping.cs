using Sankrav.Retail.Admin.Application.Restrictions;
using Sankrav.Retail.Admin.Infrastructure.Billing;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Admin.Infrastructure.Entitlements;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Admin.Infrastructure.Restrictions;

internal sealed partial class SuspensionStore
{

    private static OperationalRestrictionRecord CreateOperationalRestrictionRecordForSave(
        SavedSuspension saved) =>
        new OperationalRestrictionRecord
        {

            Id = saved.Id,
            AccountId = saved.AccountId,
            ShopId = saved.ShopId,
            Version = saved.Version,
            Mode = saved.Mode,
            EffectiveAt = saved.EffectiveAt,
            CustomerExplanation = saved.CustomerExplanation,
            InternalReason = saved.InternalReason,
            ReviewReference = saved.ReviewReference,
            ActorId = saved.ActorId,
            SessionId = saved.SessionId,
            RecordedAt = saved.RecordedAt,
            OperationKey = saved.OperationKey,
            PayloadDigest = saved.PayloadDigest,
        };
}
