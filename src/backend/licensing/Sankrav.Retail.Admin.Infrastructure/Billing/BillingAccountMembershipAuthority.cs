using Sankrav.Retail.Admin.Infrastructure.Data.Records;
using Sankrav.Retail.Shared.Web.Persistence;
using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.BillingAccounts;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Admin.Infrastructure.Billing;

/// <summary>
/// Licensing-owned membership check: the actor's active role in the account, locked FOR SHARE in the
/// delegation transaction so a concurrent removal waits until the use commits or rolls back.
/// </summary>
internal sealed class BillingAccountMembershipAuthority(LicensingDbContext db) : IBillingAccountDelegationAuthority
{

    public async Task<ErrorOr<Success>> AuthorizeAsync(
        Guid accountId,
        Guid actorId,
        string action,
        CancellationToken cancellationToken)
    {
        var roles = await db.Set<Sankrav.Retail.Admin.Domain.Entities.BillingAccountMember>()
            .AsNoTracking()
            .Where(
                persistedRow => ((persistedRow.AccountId == accountId
                && persistedRow.MerchantUserId == actorId)
                && persistedRow.Status == (Sankrav.Retail.Admin.Domain.Entities.BillingAccountMemberStatus)((int)BillingAccountMemberStatus
                    .Active)))
            .ForShare()
            .Select(persistedRow => (int)persistedRow.Role)
            .ToListAsync(cancellationToken);
        return roles is [var role]
                && BillingAccountRules.Allows((BillingAccountRole)role, action) ? Result.Success : Errors.Billing.AccountAccessDenied;
    }
}
