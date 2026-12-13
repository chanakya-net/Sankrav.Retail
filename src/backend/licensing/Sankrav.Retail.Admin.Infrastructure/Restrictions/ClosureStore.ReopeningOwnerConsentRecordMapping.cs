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

    private static ReopeningOwnerConsentRecord CreateReopeningOwnerConsentRecordForSaveOwnerConsent(
        Guid account,
        ReopeningTarget target,
        (Guid Actor, String Name) signatory,
        Guid operation,
        DateTimeOffset now,
        ReopeningAuthorityV1 owner)
    {
        var (actor, name) = signatory;
        return new ReopeningOwnerConsentRecord
        {

            AccountId = account,
            ClosureId = target.ClosureId,
            ShopId = target.ShopId,
            AffiliationId = target.AffiliationRequestId,
            ActorId = actor,
            DisplayName = name,
            OperationKey = operation,
            ConsentedAt = now,
            MembershipId = owner.MembershipId,
            OwnerVersion = owner.Version,
        };
    }
}
