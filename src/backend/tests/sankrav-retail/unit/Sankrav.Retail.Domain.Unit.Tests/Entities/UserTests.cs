using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Events;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Unit.Tests.Entities;

public class UserTests
{
    [Fact]
    public void AccountProjectionUsesVerifiedContactAndRaisesRegistrationOnlyOnce()
    {
        var user = User.FromAccount(" USER@Test.COM ", "First Last");

        Assert.Equal("user@test.com", user.Email);
        Assert.True(user.IsEmailVerified);
        Assert.Equal("First", user.FirstName);
        Assert.Equal("Last", user.LastName);
        user.SetLanguage("hi-IN");
        var version = user.SecurityVersion;
        user.ProjectAccount("user@test.com", "Mononym");
        Assert.Equal(version, user.SecurityVersion);
        Assert.Equal("Mononym", user.FirstName);
        Assert.Empty(user.LastName);
        user.ProjectAccount("new@test.com", "Updated User");
        Assert.Equal("hi-IN", user.Language);
        Assert.Equal(version + 1, user.SecurityVersion);
        var evt = Assert.IsType<UserRegisteredEvent>(Assert.Single(user.DomainEvents));
        Assert.Equal(user.Id, evt.UserId);
        Assert.Equal("user@test.com", evt.Email);
    }

    [Fact]
    public void AddShopMembership_AttachesMembershipToUser()
    {
        var user = User.FromAccount("user@test.com", "First Last");
        var shop = Shop.Create("Main", "Address", "City", "State", "560001", null, null, null);
        var membership = ShopMembership.Create(shop.Id, user.Id, ShopRole.Owner, true);

        shop.AddMembership(membership);
        user.AddShopMembership(membership);

        var added = Assert.Single(user.ShopMemberships);
        Assert.Equal(user.Id, added.UserId);
        Assert.Equal(user.Id, added.User.Id);
        Assert.Equal(shop.Id, added.ShopId);
    }

    [Fact]
    public void AddShopMembership_RecordsBusinessHistory()
    {
        var user = User.FromAccount("owner@test.com", "Real Owner");
        Assert.False(user.RequiresOperatorRecovery);

        user.AddShopMembership(ShopMembership.Create(Guid.NewGuid(), user.Id, ShopRole.Staff, false));

        Assert.True(user.RequiresOperatorRecovery);
    }

    [Fact]
    public void BusinessHistory_IsNeverCleared()
    {
        var user = User.FromAccount("owner@test.com", "Real Owner");
        user.AddShopMembership(ShopMembership.Create(Guid.NewGuid(), user.Id, ShopRole.Owner, true));

        user.ProjectAccount("owner@test.com", "Other Name");
        user.SetLoginEnabled(false);
        user.InvalidateSessions();

        Assert.True(user.RequiresOperatorRecovery);
        var setter = typeof(User).GetProperty(nameof(User.RequiresOperatorRecovery))!.SetMethod!;
        Assert.True(setter.IsPrivate);
    }
}
