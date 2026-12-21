using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Shared.Web.Persistence;

namespace Sankrav.Retail.Admin.Infrastructure.Billing;

public interface IBillingOwnershipReader
{
    Task<bool> OwnsAsync(Guid actor, CancellationToken ct);
}

internal sealed class BillingOwnershipReader(LicensingDbContext db) : IBillingOwnershipReader
{
    public async Task<bool> OwnsAsync(Guid actor, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.SetLocalConfigAsync(LicensingSessionSetting.BillingActorId, actor.ToString("D"), ct);
        // Each billing account has at most one active owner, enforced by its filtered unique index.
        var owns = await db.Set<BillingAccountMember>().AsNoTracking().AnyAsync(m =>
            m.MerchantUserId == actor && m.Status == BillingAccountMemberStatus.Active && m.Role == BillingAccountRole.Owner, ct);
        await tx.CommitAsync(ct);
        return owns;
    }
}
