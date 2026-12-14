using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Integration.Tests;

public sealed partial class SessionLifecycleIntegrationTests
{
    private const string DeletionPath = "/api/auth/account-deletion-requests";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeletionRequest_RecordsOnlyTheCallerOnce_AndLeavesAccessIntact(bool ownsShop)
    {
        using var client = Client();
        var enrolled = await EnrollAsync(client, Email());
        var other = await EnrollAsync(client, Email());
        var otherId = other.GetProperty("user").GetProperty("id").GetGuid();
        var userId = enrolled.GetProperty("user").GetProperty("id").GetGuid();
        var token = enrolled.GetProperty("accessToken").GetString()!;
        if (ownsShop)
        {
            token = (await CreateShopAsync(client, token)).AccessToken;
        }

        var intent = new { confirmed = true, userId = otherId };
        using var first = await SendAsync(client, HttpMethod.Post, DeletionPath, token, intent);
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        var recorded = await DeletionTimeAsync(userId);
        Assert.NotNull(recorded);

        using var repeated = await SendAsync(client, HttpMethod.Post, DeletionPath, token, intent);
        Assert.Equal(HttpStatusCode.Accepted, repeated.StatusCode);
        Assert.Equal(recorded, await DeletionTimeAsync(userId));
        Assert.Null(await DeletionTimeAsync(otherId));

        using var access = await SendAsync(client, HttpMethod.Get, "/api/shops/me", token);
        Assert.Equal(HttpStatusCode.OK, access.StatusCode);
        if (ownsShop)
        {
            using var members = await SendAsync(client, HttpMethod.Get, "/api/users", token);
            Assert.Equal(HttpStatusCode.OK, members.StatusCode);
        }
    }

    [Fact]
    public async Task DeletionRequest_RequiresLiveSignInAndConfirmation()
    {
        using var client = Client();
        var intent = new { confirmed = true };
        using var anonymous = await client.PostAsJsonAsync(DeletionPath, intent);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        var enrolled = await EnrollAsync(client, Email());
        var userId = enrolled.GetProperty("user").GetProperty("id").GetGuid();
        var token = enrolled.GetProperty("accessToken").GetString()!;
        using var declined = await SendAsync(client, HttpMethod.Post, DeletionPath, token, new { confirmed = false });
        Assert.Equal(HttpStatusCode.BadRequest, declined.StatusCode);

        var refreshToken = enrolled.GetProperty("refreshToken").GetString();
        using var logout = await client.PostAsJsonAsync("/api/auth/token/revoke", new { refreshToken });
        logout.EnsureSuccessStatusCode();
        using var revoked = await SendAsync(client, HttpMethod.Post, DeletionPath, token, intent);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        Assert.Null(await DeletionTimeAsync(userId));
    }

    [Fact]
    public async Task StaffWithoutBillingAuthorityCanRequestDeletionForThemselvesOnly()
    {
        using var client = Client();
        var owner = await EnrollAsync(client, Email());
        var (shopId, ownerToken) = await CreateShopAsync(client, owner.GetProperty("accessToken").GetString()!);
        var email = Email();
        using var staff = new HttpRequestMessage(HttpMethod.Post, "/api/users")
        {
            Content = JsonContent.Create(new
            {
                email,
                password = Password,
                firstName = "Test",
                lastName = "Staff",
                phoneNumber = (string?)null,
                role = "Staff",
                shopIds = new[] { shopId }
            })
        };
        using var seeded = await client.SeedVerifiedStaffAsync(staff);
        seeded.EnsureSuccessStatusCode();
        var signedIn = await LoginAsync(client, email);
        var token = signedIn.GetProperty("accessToken").GetString()!;
        var userId = signedIn.GetProperty("user").GetProperty("id").GetGuid();

        using var accepted = await SendAsync(client, HttpMethod.Post, DeletionPath, token, new { confirmed = true });

        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        Assert.NotNull(await DeletionTimeAsync(userId));
        Assert.Null(await DeletionTimeAsync(owner.GetProperty("user").GetProperty("id").GetGuid()));
        using var membership = await SendAsync(client, HttpMethod.Get, "/api/users", ownerToken);
        Assert.Equal(HttpStatusCode.OK, membership.StatusCode);
    }

    private async Task<DateTimeOffset?> DeletionTimeAsync(Guid userId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Users.Where(user => user.Id == userId).Select(user => user.AccountDeletionRequestedAt).SingleAsync();
    }
}
