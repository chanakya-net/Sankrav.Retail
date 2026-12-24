using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.Shops.Setup;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Retail.Infrastructure.Licensing;
using Sankrav.Retail.Infrastructure.Repositories;

namespace Sankrav.Retail.Integration.Tests;

internal static class ExpirySettingsFixture
{
    public static ShopSetupAccess Access(ApplicationDbContext db)
    {
        var work = new UnitOfWork(db);
        return new(work, new ShopRepository(db), new MembershipAuthorityRepository(db, work),
            new FixtureAuthority(), new TenantWriteScope(db), new ShopLicenceFence(db, new LicenceActionPolicy(), TimeProvider.System));
    }

    public static SessionClaims Session(Guid actor, Guid shop) => new(actor, Guid.NewGuid(), 0, 0, shop, "Owner");

    // These fixtures seed users directly and exercise expiry storage without running an HTTP auth host.
    private sealed class FixtureAuthority : ILiveSessionAuthority
    {
        public Task<bool> IsValidAsync(SessionClaims claims, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> HasStrongProofAsync(SessionClaims claims, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }
}
