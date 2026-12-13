using ErrorOr;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Entitlements;
using Sankrav.Retail.Admin.Application.Trials;
using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Infrastructure.Billing;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Sankrav.Retail.Admin.Infrastructure.Trials;

internal sealed partial class TrialStore
{

    private static ShopTrialInboxRecord CreateShopTrialInboxRecordForSave(
        ShopTrialConsentV1 consent,
        TrialAffiliation? affiliation,
        TrialHistory? history,
        TrialDeliveryProof proof,
        ShopTrialDeliveryResultV1 result) =>
        new ShopTrialInboxRecord
        {

            EventId = consent.EventId,
            ShopId = consent.ShopId,
            ActorId = consent.ActorId,
            OperationKey = consent.Acceptance.OperationKey,
            AccountId = affiliation?.AccountId,
            TermId = history?.TermId,
            ReplayId = proof.ReplayId,
            Digest = proof.Digest,
            Status = result.Status,
            Reason = result.Reason,
        };
}
