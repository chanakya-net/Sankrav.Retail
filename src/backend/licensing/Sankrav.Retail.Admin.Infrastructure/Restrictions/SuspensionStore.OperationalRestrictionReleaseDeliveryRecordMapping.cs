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

    private static OperationalRestrictionReleaseDeliveryRecord CreateOperationalRestrictionReleaseDeliveryRecordForRelease(
        SavedRelease release,
        SavedSuspension saved,
        ReleaseShopImpact shop,
        EntitlementSnapshotV1 snapshot) =>
        new OperationalRestrictionReleaseDeliveryRecord
        {

            ReleaseId = release.Id,
            AccountId = saved.AccountId,
            ShopId = shop.ShopId,
            EventId = snapshot.EventId,
        };
}
