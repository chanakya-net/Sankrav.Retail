using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sankrav.Retail.Infrastructure.Account;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Integration.Tests;

[Collection(IntegrationTestGroup.Name)]
public sealed class AccountInvitationDeliveryTests(PostgreSqlTestFixture fixture) : IAsyncLifetime
{
    private const string Email = "member@example.test";
    private readonly ApiWebApplicationFactory _factory = new(fixture, runtimeIdentityOutsideRequests: true);
    private SyntheticAccounts Accounts => _factory.Services.GetRequiredService<SyntheticAccounts>();

    public ValueTask InitializeAsync() => _factory.InitializeAsync();
    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task LostAcknowledgementRetriesExactlyTheOriginalOfferAndNeverCreatesAPlaceholder()
    {
        using var client = await CreateSutAsync();
        var (_, id) = await InviteAsync(client);
        Accounts.LoseRegistrationReply = true;
        await DeliverAsync();
        var original = Assert.Single(Accounts.Registered);
        Assert.Equal(id, original.Offer.InvitationId);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await db.Users.AnyAsync(u => u.Email == Email));
        var row = await db.ShopInvitations.AsNoTracking().SingleAsync(i => i.Id == id);
        Assert.Null(row.ChallengeId);
        Assert.NotNull(row.NextAttempt);
        Assert.InRange(original.Expires - DateTimeOffset.UtcNow, TimeSpan.FromDays(6.99), TimeSpan.FromDays(7));

        Accounts.LoseRegistrationReply = false;
        await db.ShopInvitations.Where(i => i.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(i => i.NextAttempt, DateTimeOffset.UtcNow.AddSeconds(-1)));
        await DeliverAsync();
        Assert.Equal(original, Accounts.Registered.Last());
        Assert.Equal(2, Accounts.Registered.Count);
        var sent = await db.ShopInvitations.AsNoTracking().SingleAsync(i => i.Id == id);
        Assert.Equal("Submitted", sent.DeliveryState);
        Assert.NotNull(sent.ChallengeId);
        Assert.NotEqual(Email, sent.MaskedEmail);
        Assert.Null(sent.NextAttempt);
    }

    [Fact]
    public async Task WithdrawalAfterLostAcknowledgementCancelsByOffer()
    {
        using var client = await CreateSutAsync();
        var (shop, id) = await InviteAsync(client);
        Accounts.LoseRegistrationReply = true;
        await DeliverAsync();
        var original = Assert.Single(Accounts.Registered);

        using var removed = await client.DeleteAsync($"/api/shops/{shop}/invitations/{id}");
        removed.EnsureSuccessStatusCode();
        await DeliverAsync();
        Assert.Equal(original.Offer, Assert.Single(Accounts.Cancellations));
        Accounts.LoseRegistrationReply = false;
        var late = await Accounts.RegisterAsync(original, default);
        Assert.Equal("Cancelled", late.Delivery);
    }

    [Fact]
    public async Task FreshHandoffAfterLostJoinReplyReturnsExistingMembership()
    {
        using var client = await CreateSutAsync();
        var (shop, _) = await InviteAsync(client);
        var first = await Accounts.HandoffAsync(_factory, Email);
        using var accepted = await client.SignInAsync(Email, handoff: first);
        var retry = await Accounts.HandoffAsync(_factory, Email);
        using var repeated = await client.SignInAsync(Email, handoff: retry);
        var sessions = await Task.WhenAll(
            accepted.Content.ReadFromJsonAsync<JsonElement>(),
            repeated.Content.ReadFromJsonAsync<JsonElement>());
        var user = sessions[0].GetProperty("user").GetProperty("id").GetGuid();
        Assert.Equal(user, sessions[1].GetProperty("user").GetProperty("id").GetGuid());
        Assert.Equal(shop, sessions[1].GetProperty("activeShopId").GetGuid());
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(1, await db.ShopMemberships.CountAsync(m => m.ShopId == shop && m.UserId == user));
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM account_join_audit").SingleAsync());
    }

    private async Task DeliverAsync()
    {
        using var scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<InvitationDelivery>().RunAsync(default);
    }

    private async Task<HttpClient> CreateSutAsync()
    {
        using var result = await _factory.SignInAsync("owner@example.test");
        var auth = await result.Content.ReadFromJsonAsync<JsonElement>();
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", auth.GetProperty("accessToken").GetString());
        return client;
    }

    private static async Task<(Guid Shop, Guid Id)> InviteAsync(HttpClient client)
    {
        using var create = await client.PostAsJsonAsync("/api/shops", new
        {
            name = "Invitation shop",
            address = "42 MG Road",
            city = "Bengaluru",
            state = "Karnataka",
            pincode = "560001"
        });
        create.EnsureSuccessStatusCode();
        var session = await create.Content.ReadFromJsonAsync<JsonElement>();
        var shop = session.GetProperty("activeShopId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
        using var invitation = await client.PostAsJsonAsync($"/api/shops/{shop}/invitations", new { email = Email, role = "Manager" });
        invitation.EnsureSuccessStatusCode();
        Assert.DoesNotContain(Email, await invitation.Content.ReadAsStringAsync());
        return (shop, (await invitation.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("invitationId").GetGuid());
    }
}
