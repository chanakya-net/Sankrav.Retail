using ErrorOr;
using Sankrav.Retail.Application.Features.Billing;
using static Sankrav.Retail.Infrastructure.Billing.ShopAffiliationConsentStore;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Retail.Infrastructure.Data.Records;
using Sankrav.Retail.Infrastructure.Licensing;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Security;
using Sankrav.Retail.Shared.Web.Delivery;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Owner = Sankrav.Retail.Infrastructure.Billing.ShopAffiliationConsentStore.LiveOwner;
using System.Text.Json;
using static Sankrav.Retail.Shared.Contracts.V1.CoverageTransfersV1;

namespace Sankrav.Retail.Infrastructure.Billing;

internal sealed partial class CoverageTransferShopConsentStore
{

    private static CoverageTransferConsentEventRecord CreateCoverageTransferConsentEventRecordForSave(
        Guid id,
        CoverageTransferOwnerTermsV1 terms,
        LiveOwner owner,
        (Guid Key, string Hash) operation,
        (string Kind, int Generation) decision,
        DateTimeOffset now) =>
        new CoverageTransferConsentEventRecord
        {

            Id = id,
            ShopId = terms.Transfer.ShopId,
            AccountId = terms.Transfer.SourceAccountId,
            DestinationAccountId = terms.Transfer.DestinationAccountId,
            TransferId = terms.Transfer.TransferId,
            ProposalRevision = terms.Transfer.ProposalRevision,
            TermsDigest = terms.Transfer.TermsDigest,
            AffiliationRequestId = terms.SourceAffiliationId,
            ActorId = owner.ActorId,
            MembershipId = owner.MembershipId,
            AuthorityVersion = owner.Version,
            OperationKey = operation.Key,
            RequestHash = operation.Hash,
            Generation = decision.Generation,
            Kind = decision.Kind,
            RecordedAt = now,
        };
}
