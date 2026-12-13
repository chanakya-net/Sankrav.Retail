using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Admin.Application.AdminIdentities;
using Sankrav.Retail.Admin.Domain.Entities;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Admin.Infrastructure.AdminIdentities;

internal static class AdminAuthorityLocks
{

    // Shared by grant removal, disable and credential resets. The next statement observes the preceding
    // writer's committed state at READ COMMITTED, even when separate identities were changed.
    internal static Task LockOwnerFenceAsync(
        LicensingDbContext context,
        CancellationToken token) =>
        context.Set<InitialAdminBootstrap>()
        .Where(row => row.Id == 1)
        .Select(row => row.Id)
        .ForUpdate()
        .ToListAsync(token);

    internal static IQueryable<AdminIdentity> RecoverableOwners(LicensingDbContext context) =>
        context.Set<AdminIdentity>().Where(owner => owner.MfaEnrolledAt != null && owner.DeactivatedAt == null
            && (owner.Capabilities & AdminCapability.PlatformOwner) == AdminCapability.PlatformOwner);

    internal static async Task<AdminSession?> LockSessionAsync(LicensingDbContext context, AdminSessionCaller caller,
        CancellationToken token)
    {
        var rows = await context
            .Set<AdminSession>()
            .Where(row => row.Id == caller.SessionId
            && row.AdminId == caller.AdminId)
            .ForUpdate()
            .ToListAsync(token);
        return rows.SingleOrDefault();
    }

    internal static Task<List<AdminSession>> LockOpenSessionsAsync(LicensingDbContext context, Guid adminId,
        CancellationToken token) => context
            .Set<AdminSession>()
            .Where(row => row.AdminId == adminId
            && row.RevokedAt == null)
            .OrderBy(row => row.Id)
            .ForUpdate()
            .ToListAsync(token);
}
