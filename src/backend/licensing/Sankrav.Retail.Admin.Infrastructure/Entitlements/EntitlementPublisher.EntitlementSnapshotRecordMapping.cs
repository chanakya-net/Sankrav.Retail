using Sankrav.Retail.Admin.Application.Entitlements;
using Sankrav.Retail.Admin.Application.Status;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Admin.Infrastructure.Status;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Security;
using Sankrav.Retail.Shared.Web.Delivery;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;

namespace Sankrav.Retail.Admin.Infrastructure.Entitlements;

internal sealed partial class EntitlementPublisher
{

    private static EntitlementSnapshotRecord CreateEntitlementSnapshotRecordForAppend(
        EntitlementSnapshotV1 snapshot) =>
        new EntitlementSnapshotRecord
        {

            EventId = snapshot.EventId,
            AccountId = snapshot.AccountId,
            ShopId = snapshot.ShopId,
            AffiliationRequestId = snapshot.AffiliationRequestId,
            AccountRevision = snapshot.Account!.Revision,
            ShopRevision = snapshot.Shop!.Revision,
            ClosureRevision = snapshot.Shop.ClosureRevision,
            PublisherProtocol = 2,
        };
}
