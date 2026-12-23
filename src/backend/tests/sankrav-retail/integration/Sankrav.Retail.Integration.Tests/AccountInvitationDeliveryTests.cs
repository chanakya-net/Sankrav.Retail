using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sankrav.Identity.AspNetCore;
using Sankrav.Identity.Contracts;
using Sankrav.Retail.Domain.Entities;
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
    public async Task OpenIdOnlyInvitationCreatesMembershipButOnlyOrdinarySignInIssuesASession()
    {
        using var client = await CreateSutAsync();
        var (shop, _) = await InviteAsync(client);
        var token = await Accounts.HandoffAsync(_factory, Email);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await db.Users.AnyAsync(u => u.Email == Email));

        using var reply = await Accounts.CompleteAsync(_factory, "Unavailable Profile", Email, token);
        Assert.True(Accounts.LastAuthorization?.RequireMfa);
        var joined = await reply.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("joined", joined.GetProperty("outcome").GetString());
        Assert.Equal(JsonValueKind.Null, joined.GetProperty("session").ValueKind);
        Assert.Equal(shop, joined.GetProperty("shopId").GetGuid());
        var userId = joined.GetProperty("userId").GetGuid();
        var user = await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId);
        Assert.Equal(Email, user.Email);
        Assert.Equal(Email, user.FirstName);
        Assert.True(user.IsEmailVerified);
        Assert.True(await db.ShopMemberships.AnyAsync(m => m.UserId == userId && m.ShopId == shop));
        Assert.False(await db.AuthSessions.AnyAsync(s => s.UserId == userId));

        Accounts.VerifiedEmail = false;
        using var refused = await Accounts.CompleteAsync(_factory, "Test Cashier", Email);
        Assert.Equal("email-needed", (await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("outcome").GetString());
        Assert.False(await db.AuthSessions.AnyAsync(s => s.UserId == userId));

        Accounts.VerifiedEmail = true;
        using var signed = await client.SignInAsync(Email, "Test Cashier");
        var session = await signed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(shop, session.GetProperty("activeShopId").GetGuid());
        Assert.Equal(userId, session.GetProperty("user").GetProperty("id").GetGuid());
        Assert.Equal("Test", session.GetProperty("user").GetProperty("firstName").GetString());
        Assert.Single(await db.AuthSessions.Where(s => s.UserId == userId).ToListAsync());
    }

    [Fact]
    public async Task JoiningAtASecondaryAddressPreservesTheLinkedProfileAndExistingSession()
    {
        const string primary = "primary@example.test";
        using var client = await CreateSutAsync();
        var (shop, _) = await InviteAsync(client);
        using var signed = await _factory.SignInAsync(primary, "Asha Menon");
        var session = await signed.Content.ReadFromJsonAsync<JsonElement>();
        var userId = session.GetProperty("user").GetProperty("id").GetGuid();
        using var previousDevice = _factory.CreateClient();
        previousDevice.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var links = db.Set<AccountLink>().AsNoTracking().Where(link => link.UserId == userId);
        // Make the previous projection distinguishable even when both callbacks land in the same second.
        await links.ExecuteUpdateAsync(set => set.SetProperty(link => link.ProjectedAt, link => link.ProjectedAt - 60));
        var before = await links.SingleAsync();
        Accounts.AddVerifiedEmail(primary, Email);

        var token = await Accounts.HandoffAsync(_factory, Email);
        using var reply = await Accounts.CompleteAsync(_factory, "No Profile", Email, token);
        var joined = await reply.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("joined", joined.GetProperty("outcome").GetString());
        Assert.Equal(userId, joined.GetProperty("userId").GetGuid());
        Assert.Equal(JsonValueKind.Null, joined.GetProperty("session").ValueKind);
        Assert.True(await db.ShopMemberships.AnyAsync(m => m.UserId == userId && m.ShopId == shop));
        var profile = await db.Users.AsNoTracking().SingleAsync(u => u.Id == userId);
        Assert.Equal(primary, profile.Email);
        Assert.Equal("Asha", profile.FirstName);
        Assert.Equal("Menon", profile.LastName);
        var after = await links.SingleAsync();
        Assert.Equal(before.ProjectedAt, after.ProjectedAt);
        Assert.Equal(before.ContactVersion, after.ContactVersion);
        using var active = await previousDevice.GetAsync("/api/shops/me");
        active.EnsureSuccessStatusCode();

        using var ordinary = await _factory.SignInAsync(primary, "Asha Menon");
        using var stillActive = await previousDevice.GetAsync("/api/shops/me");
        stillActive.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task JoiningAtAnAddressAlreadyProjectedForAnotherRetailUserIsDenied()
    {
        const string primary = "primary@example.test";
        using var client = await CreateSutAsync();
        var (shop, id) = await InviteAsync(client);
        using var other = await _factory.SignInAsync(Email, "Prior Owner");
        Accounts.ChangeEmail(Email, "other@example.test");
        using var signed = await _factory.SignInAsync(primary, "Asha Menon");
        Accounts.AddVerifiedEmail(primary, Email);

        var token = await Accounts.HandoffAsync(_factory, Email);
        using var reply = await Accounts.CompleteAsync(_factory, "No Profile", Email, token);
        await SyntheticAccounts.AssertDeniedAsync(reply);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Null((await db.ShopInvitations.SingleAsync(i => i.Id == id)).AcceptedAt);
        Assert.Single(await db.ShopMemberships.Where(m => m.ShopId == shop).ToListAsync());
        Assert.Equal("Prior", (await db.Users.SingleAsync(u => u.Email == Email)).FirstName);
        Assert.Equal("Asha", (await db.Users.SingleAsync(u => u.Email == primary)).FirstName);
    }

    [Fact]
    public async Task WeakInvitationCannotCreateAnAccountOrSpendTheHandoff()
    {
        using var client = await CreateSutAsync();
        await InviteAsync(client);
        var token = await Accounts.HandoffAsync(_factory, Email);
        using var refused = await Accounts.CompleteAsync(_factory, "No Profile", Email, token, mfa: false);
        var result = await refused.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("second-factor-needed", result.GetProperty("outcome").GetString());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("session").ValueKind);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await db.Users.AnyAsync(u => u.Email == Email));
        using var strong = await Accounts.CompleteAsync(_factory, "No Profile", Email, token);
        Assert.Equal("joined", (await strong.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("outcome").GetString());
    }

    [Fact]
    public async Task OpenIdOnlyInvitationMustMatchTheRegisteredChallenge()
    {
        using var client = await CreateSutAsync();
        var (_, id) = await InviteAsync(client);
        var token = await Accounts.HandoffAsync(_factory, Email);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var replaced = Guid.NewGuid();
        await db.ShopInvitations.Where(i => i.Id == id)
            .ExecuteUpdateAsync(set => set.SetProperty(i => i.ChallengeId, replaced));
        using var denied = await Accounts.CompleteAsync(_factory, "No Profile", Email, token);
        await SyntheticAccounts.AssertDeniedAsync(denied);
        Assert.False(await db.Users.AnyAsync(u => u.Email == Email));
        Assert.Null((await db.ShopInvitations.SingleAsync(i => i.Id == id)).AcceptedAt);
    }

    [Theory]
    [InlineData("user")]
    [InlineData("shop")]
    [InlineData("missing")]
    [InlineData("malformed")]
    public async Task PostJoinSignInRejectsMismatchedOrIncompleteHints(string mismatch)
    {
        using var client = await CreateSutAsync();
        var (shop, _) = await InviteAsync(client);
        var token = await Accounts.HandoffAsync(_factory, Email);
        using var reply = await Accounts.CompleteAsync(_factory, "No Profile", Email, token);
        var joined = await reply.Content.ReadFromJsonAsync<JsonElement>();
        var user = joined.GetProperty("userId").GetGuid();

        using var browser = await SyntheticAccounts.BrowserAsync(_factory);
        var (tabSecret, path) = await Accounts.StartAsync(browser, "Test Cashier", Email);
        await SyntheticAccounts.CallbackAsync(browser, path);
        var expectedUser = mismatch == "user" ? Guid.NewGuid() : user;
        var expectedShop = mismatch == "shop" ? Guid.NewGuid() : shop;
        browser.DefaultRequestHeaders.Add("X-Retail-Joined-User", expectedUser.ToString("D"));
        if (mismatch != "missing")
        {
            browser.DefaultRequestHeaders.Add("X-Retail-Joined-Shop", mismatch == "malformed" ? "invalid" : expectedShop.ToString("D"));
        }

        using var denied = await browser.PostAsJsonAsync("/api/identity/complete", new { tabSecret });
        await SyntheticAccounts.AssertDeniedAsync(denied);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await db.AuthSessions.AnyAsync(s => s.UserId == user));
    }

    [Fact]
    public async Task AccountClosedRevokesAnInvitedMemberWithoutDeletingShopHistoryOrRevokingTheOwner()
    {
        using var owner = await CreateSutAsync();
        var (shop, offer) = await InviteAsync(owner);
        var handoff = await Accounts.HandoffAsync(_factory, Email);
        using var admitted = await _factory.SignInAsync(Email, handoff: handoff);
        var session = await admitted.Content.ReadFromJsonAsync<JsonElement>();
        var user = session.GetProperty("user").GetProperty("id").GetGuid();
        using var member = _factory.CreateClient();
        member.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
        using var before = await member.GetAsync("/api/shops/me");
        before.EnsureSuccessStatusCode();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var links = db.Set<AccountLink>().AsNoTracking().Where(link => link.UserId == user);
        var link = await links.SingleAsync();
        var closed = new LifecycleEvent(Guid.NewGuid().ToString("D"), 1, 1, link.Subject, "AccountClosed", 1,
            JsonSerializer.SerializeToElement(new { revision = 2 }));
        var batch = new Delivery(link.Issuer, "retail", 1, 2, [closed]);
        Assert.True(await scope.ServiceProvider.GetRequiredService<IIdentityInbox>().CommitAsync(batch, default));

        using var after = await member.GetAsync("/api/shops/me");
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, after.StatusCode);
        using var stillActive = await owner.GetAsync("/api/shops/me");
        stillActive.EnsureSuccessStatusCode();
        Assert.True((await links.SingleAsync()).Retired);
        Assert.True(await db.ShopMemberships.AnyAsync(m => m.ShopId == shop && m.UserId == user));
        Assert.True(await db.ShopInvitations.AnyAsync(i => i.Id == offer && i.AcceptedByUserId == user));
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
