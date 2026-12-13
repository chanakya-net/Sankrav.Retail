using ErrorOr;
using Sankrav.Retail.Application.Features.Billing;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Retail.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Billing;

internal sealed partial class ShopAffiliationConsentStore
{

    private static ShopAffiliationConsentEventRecord CreateShopAffiliationConsentEventRecordForRecord(
        ShopAffiliationRequestV1 request,
        LiveOwner owner,
        Guid operation,
        String kind,
        DateTimeOffset now) =>
        new ShopAffiliationConsentEventRecord
        {

            Id = Guid.NewGuid(),
            ShopId = request.ShopId,
            AccountId = request.AccountId,
            RequestId = request.RequestId,
            ActorId = owner.ActorId,
            MembershipId = owner.MembershipId,
            AuthorityVersion = owner.Version,
            OperationKey = operation,
            Kind = kind,
            RecordedAt = now,
            TermId = request.Term?.TermId,
            ShopName = owner.ShopName,
            OwnerName = owner.OwnerName,
            RequestExpiresAt = request.ExpiresAt,
        };
}
