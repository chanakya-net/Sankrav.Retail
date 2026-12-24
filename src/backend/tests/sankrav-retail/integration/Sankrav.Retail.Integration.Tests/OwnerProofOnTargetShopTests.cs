using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Sankrav.Retail.Integration.Tests;

/// <summary>
/// One person is staff in one shop and owner of another. A device signed in without two-step
/// verification may work the staff shop, but may not act as the owner of the other one.
/// </summary>
[Collection("Integration Tests")]
public sealed class OwnerProofOnTargetShopTests(PostgreSqlTestFixture fixture) : IAsyncLifetime
{
    private const string OwnerEmail = "two-shops@example.test";
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;
    private readonly ApiWebApplicationFactory _factory = new(fixture);

    public ValueTask InitializeAsync() => _factory.InitializeAsync();

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task ASingleStepSessionInAStaffShopCannotActAsOwnerOfAnotherShop()
    {
        var (weak, strong, owned, staffId, invitationId) = await ArrangeAsync();
        using var weakClient = weak;
        using var strongClient = strong;

        foreach (var (method, path, body) in OwnerWrites(owned, staffId, invitationId))
        {
            using var refused = await SendAsync(weakClient, method, path, body);
            Assert.True(refused.StatusCode == HttpStatusCode.Forbidden, $"{method} {path} answered {(int)refused.StatusCode}.");
            var problem = await refused.Content.ReadFromJsonAsync<JsonElement>(Ct);
            Assert.Equal("Account.SecondFactorNeeded", problem.GetProperty("code").GetString());
        }

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.False(await db.BankAccounts.AnyAsync(account => account.ShopId == owned, Ct));
            Assert.Equal("Owned", (await db.Shops.AsNoTracking().SingleAsync(shop => shop.Id == owned, Ct)).Name);
            Assert.Equal(ShopRole.Staff, (await db.ShopMemberships.AsNoTracking()
                .SingleAsync(member => member.ShopId == owned && member.UserId == staffId, Ct)).Role);
            Assert.Null((await db.Set<ShopInvitation>().AsNoTracking().SingleAsync(Ct)).RevokedAt);
        }

        // The staff shop itself and reads of the owned shop keep working on the same session.
        using var ownShops = await weakClient.GetAsync("/api/shops/me", Ct);
        Assert.Equal(HttpStatusCode.OK, ownShops.StatusCode);
        using var details = await weakClient.GetAsync($"/api/shops/{owned}", Ct);
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
    }

    [Fact]
    public async Task ATwoStepSessionInAStaffShopStillActsAsOwnerOfAnotherShop()
    {
        var (weak, strong, owned, staffId, invitationId) = await ArrangeAsync();
        using var weakClient = weak;
        using var strongClient = strong;

        foreach (var (method, path, body) in OwnerWrites(owned, staffId, invitationId))
        {
            using var accepted = await SendAsync(strongClient, method, path, body);
            Assert.True(
                accepted.IsSuccessStatusCode,
                $"{method} {path} answered {(int)accepted.StatusCode}: {await accepted.Content.ReadAsStringAsync(Ct)}");
        }
    }

    private static IEnumerable<(HttpMethod Method, string Path, object? Body)> OwnerWrites(Guid shop, Guid staffId, Guid invitationId) =>
    [
        (HttpMethod.Put, $"/api/shops/{shop}", new
        {
            name = "Renamed",
            address = "42 MG Road",
            city = "Bengaluru",
            state = "Karnataka",
            pincode = "560001",
        }),
        (HttpMethod.Put, $"/api/shops/{shop}/bank-details", new
        {
            bankName = "SBI",
            accountNumber = "123456789012",
            accountType = "Savings",
            ifscCode = "SBIN0001234",
            accountHolderName = "Asha",
        }),
        (HttpMethod.Put, $"/api/shops/{shop}/tax-profile", new { stateCode = "29", taxRegime = "Unregistered" }),
        (HttpMethod.Patch, $"/api/shops/{shop}/members/{staffId}", new { role = "Manager", status = "Active", expectedVersion = 0L }),
        (HttpMethod.Post, $"/api/shops/{shop}/invitations", new { email = "second@example.test", role = "Staff" }),
        (HttpMethod.Delete, $"/api/shops/{shop}/invitations/{invitationId}", null),
    ];

    private async Task<(HttpClient Weak, HttpClient Strong, Guid Owned, Guid StaffId, Guid InvitationId)> ArrangeAsync()
    {
        using var employer = await SignedInAsync("employer@example.test");
        var staffShop = await CreateShopAsync(employer, "Employer");

        // Enrol the person as staff first, so the single-step sign-in lands in the staff shop.
        var personId = await EnrolAsync(OwnerEmail);
        await SeedMembershipAsync(staffShop, personId, ShopRole.Staff);
        var weak = await SignedInAsync(OwnerEmail, mfa: false);

        var strong = await SignedInAsync(OwnerEmail);
        using var creator = await SignedInAsync(OwnerEmail);
        var owned = await CreateShopAsync(creator, "Owned");
        var staffId = await EnrolAsync("helper@example.test");
        await SeedMembershipAsync(owned, staffId, ShopRole.Staff);
        using var invited = await creator.PostAsJsonAsync(
            $"/api/shops/{owned}/invitations",
            new { email = "first@example.test", role = "Staff" },
            Ct);
        invited.EnsureSuccessStatusCode();
        var invitation = await invited.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return (weak, strong, owned, staffId, invitation.GetProperty("invitationId").GetGuid());
    }

    private async Task<Guid> EnrolAsync(string email)
    {
        using var response = await _factory.SignInAsync(email);
        return (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("user").GetProperty("id").GetGuid();
    }

    private async Task<HttpClient> SignedInAsync(string email, bool mfa = true)
    {
        using var response = await _factory.SignInAsync(email, mfa: mfa);
        var session = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
        return client;
    }

    private static async Task<Guid> CreateShopAsync(HttpClient client, string name)
    {
        using var response = await client.PostAsJsonAsync("/api/shops", new
        {
            name,
            address = "42 MG Road",
            city = "Bengaluru",
            state = "Karnataka",
            pincode = "560001",
        }, Ct);
        response.EnsureSuccessStatusCode();
        var scope = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new("Bearer", scope.GetProperty("accessToken").GetString());
        return scope.GetProperty("activeShopId").GetGuid();
    }

    private async Task SeedMembershipAsync(Guid shopId, Guid userId, ShopRole role)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Add(ShopMembership.Create(shopId, userId, role, isDefault: false));
        await db.SaveChangesAsync(Ct);
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string path, object? body)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Content = body is null ? null : JsonContent.Create(body);
        return await client.SendAsync(request, Ct);
    }
}
