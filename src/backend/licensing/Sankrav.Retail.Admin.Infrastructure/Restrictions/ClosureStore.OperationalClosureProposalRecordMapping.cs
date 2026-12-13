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

    private static OperationalClosureProposalRecord CreateOperationalClosureProposalRecordForInsertProposal(
        SavedClosureProposal item) =>
        new OperationalClosureProposalRecord
        {

            Id = item.Id,
            AccountId = item.AccountId,
            OperationKey = item.OperationKey,
            ActorId = item.ActorId,
            BillingRevision = item.BillingRevision,
            FinancialTreatment = ShopClosuresV1.FinancialTreatment,
            ScopeDigest = item.ScopeDigest,
            Scope = JsonSerializer.Serialize(item.Targets, EntitlementSnapshotsV1.Json),
            RecordedAt = item.RecordedAt,
            ExpiresAt = item.ExpiresAt,
        };
}
