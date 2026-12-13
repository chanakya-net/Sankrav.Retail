using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Billing;
using Sankrav.Retail.Domain.Enums;
using static Sankrav.Retail.Infrastructure.Billing.ShopAffiliationConsentStore;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Retail.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using System.Text.Json;

namespace Sankrav.Retail.Infrastructure.Billing;

internal sealed partial class TrialActivationConsentStore
{

    private static ShopTrialConsentRecord CreateShopTrialConsentRecordForRecord(
        ShopTrialConsentV1 consent,
        Guid shop,
        LiveOwner owner,
        ShopTrialAcceptanceV1 accepted,
        DateTimeOffset at,
        Int32 members) =>
        new ShopTrialConsentRecord
        {

            EventId = consent.EventId,
            ShopId = shop,
            ActorId = owner.ActorId,
            MembershipId = owner.MembershipId,
            AuthorityVersion = owner.Version,
            OperationKey = accepted.OperationKey,
            AcceptedAt = at,
            ActiveMembers = members,
            Payload = JsonSerializer.Serialize(consent, Json),
        };
}
