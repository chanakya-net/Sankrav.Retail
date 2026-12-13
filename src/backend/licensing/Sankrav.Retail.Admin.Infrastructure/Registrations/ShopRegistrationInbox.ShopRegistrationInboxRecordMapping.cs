using Sankrav.Retail.Admin.Application.Registrations;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Admin.Infrastructure.Registrations;

public sealed partial class ShopRegistrationInbox
{

    private static ShopRegistrationInboxRecord CreateShopRegistrationInboxRecordForReceive(
        ShopRegistrationV1 shop,
        String digest) =>
        new ShopRegistrationInboxRecord
        {

            EventId = shop.EventId,
            ShopId = shop.ShopId,
            Revision = shop.Revision,
            Digest = digest,
        };
}
