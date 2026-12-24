using ErrorOr;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.Shops.Setup;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Shops;

internal sealed class ShopSetupAccessFixture
{
    public IShopRepository Shops { get; } = Substitute.For<IShopRepository>();
    public IMembershipAuthorityRepository Authority { get; } = Substitute.For<IMembershipAuthorityRepository>();
    public ILiveSessionAuthority Sessions { get; } = Substitute.For<ILiveSessionAuthority>();
    public IUnitOfWork UnitOfWork { get; } = Substitute.For<IUnitOfWork>();
    public ITenantWriteScope Scope { get; } = Substitute.For<ITenantWriteScope>();
    public ShopSetupAccess Access { get; }

    public ShopSetupAccessFixture()
    {
        var fence = Substitute.For<IShopLicenceFence>();
        fence.EnterAsync(Arg.Any<Guid>(), Arg.Any<LicenceAction>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<ErrorOr<ShopLicenceLease>>(
                new ShopLicenceLease(call.Arg<Guid>(), null, null, null, new(LicenceOutcome.Allowed, false))));
        Authority.TryLockUserAsync(Arg.Any<Guid>(), Arg.Any<bool>(), Arg.Any<CancellationToken>()).Returns(RowLockOutcome.Acquired);
        Authority.TryLockMembershipAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(RowLockOutcome.Acquired);
        Authority.TryLockShopAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(RowLockOutcome.NotFound);
        Access = new(UnitOfWork, Shops, Authority, Sessions, Scope, fence);
    }

    public SessionClaims Session(Guid user, Guid? shop = null, Guid? sessionId = null)
    {
        var claims = new SessionClaims(user, sessionId ?? Guid.NewGuid(), 0, 0, shop, "Owner");
        Sessions.IsValidAsync(claims, Arg.Any<CancellationToken>()).Returns(true);
        Sessions.HasStrongProofAsync(claims, Arg.Any<CancellationToken>()).Returns(true);
        return claims;
    }

    public SessionClaims Member(Guid shopId, User user, ShopRole role, Shop? shop = null)
    {
        var membership = ShopMembership.Create(shopId, user.Id, role, true);
        user.AddShopMembership(membership);
        Shops.GetActiveRoleAsync(user.Id, shopId, Arg.Any<CancellationToken>()).Returns(role);
        Shops.GetByIdAsync(shopId, Arg.Any<CancellationToken>()).Returns(shop);
        Shops.GetCurrentForSetupAsync(shopId, Arg.Any<CancellationToken>()).Returns(shop);
        Authority.TryLockShopAsync(shopId, Arg.Any<CancellationToken>())
            .Returns(shop is not null ? RowLockOutcome.Acquired : RowLockOutcome.NotFound);
        Authority.LockMembershipAsync(shopId, user.Id, Arg.Any<CancellationToken>()).Returns(membership);
        return Session(user.Id, shopId);
    }

    public SessionClaims Owner(Guid shopId)
    {
        var user = User.FromAccount("bank@example.test", "Bank Owner");
        var shop = Shop.Create("Main", "Address", "City", "State", "560001", null, null, null);
        return Member(shopId, user, ShopRole.Owner, shop);
    }
}
