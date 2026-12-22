using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Retail.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Api.Unit.Tests.Infrastructure.Repositories;

public sealed class UserRepositoryTests
{
    [Fact]
    public async Task GetDisplayNamesAsync_NamesKnownUsersAndFallsBackToEmail()
    {
        await using var context = await CreateContextAsync();
        var named = User.FromAccount("olive@test.com", "Olive Owner");
        var unnamed = User.FromAccount("sam@test.com", "Sam");
        context.Entry(unnamed).Property(user => user.FirstName).CurrentValue = "";
        var outsider = User.FromAccount("out@test.com", "Out Sider");
        var shopId = Guid.NewGuid();
        await context.Users.AddRangeAsync(named, unnamed, outsider);
        await context.ShopMemberships.AddRangeAsync(
            ShopMembership.Create(shopId, named.Id, ShopRole.Owner, true),
            ShopMembership.Create(shopId, unnamed.Id, ShopRole.Staff, true),
            ShopMembership.Create(Guid.NewGuid(), outsider.Id, ShopRole.Owner, true));
        await context.SaveChangesAsync();
        var unknown = Guid.NewGuid();

        var names = await new UserRepository(context).GetDisplayNamesAsync(shopId, [named.Id, unnamed.Id, outsider.Id, unknown, named.Id]);

        Assert.Equal(2, names.Count);
        Assert.False(names.ContainsKey(outsider.Id));
        Assert.Equal("Olive Owner", names[named.Id]);
        Assert.Equal("sam@test.com", names[unnamed.Id]);
        Assert.False(names.ContainsKey(unknown));
        Assert.Empty(await new UserRepository(context).GetDisplayNamesAsync(shopId, []));
    }

    private static async Task<ApplicationDbContext> CreateContextAsync()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        var context = new ApplicationDbContext(options);
        await context.Database.EnsureCreatedAsync();
        return context;
    }
}
