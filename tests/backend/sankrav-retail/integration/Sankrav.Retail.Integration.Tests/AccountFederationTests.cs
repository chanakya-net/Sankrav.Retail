using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sankrav.Identity.AspNetCore;
using Sankrav.Identity.Contracts;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Integration.Tests;

[Collection("Integration Tests")]
public sealed class AccountFederationTests(PostgreSqlTestFixture fixture) : IAsyncLifetime
{
    private const string Issuer = "https://accounts.sankrav.test:8443";
    private const string Email = "asha@example.test";
    private const string Me = "/api/shops/me";
    private readonly ApiWebApplicationFactory _factory = new(fixture);
    private SyntheticAccounts Accounts => _factory.Services.GetRequiredService<SyntheticAccounts>();

    public ValueTask InitializeAsync() => _factory.InitializeAsync();
    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task MissingEmailAndUnavailableStatusIssueNothing()
    {
        Accounts.VerifiedEmail = false;
        using var missing = await Accounts.CompleteAsync(_factory, "Asha", Email);
        await AssertOutcomeAsync(missing, "email-needed");
        Accounts.VerifiedEmail = true;
        Accounts.Unavailable = true;
        using var unavailable = await Accounts.CompleteAsync(_factory, "Asha", Email);
        await AssertOutcomeAsync(unavailable, "unavailable");
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await db.AuthSessions.AnyAsync());
        Assert.False(await db.Users.AnyAsync());
    }

    [Fact]
    public async Task LostFirstShopResponseCanBeRetriedInTheNewScopeWithoutASecondShop()
    {
        using var client = await SignedInAsync();
        var profile = new
        {
            name = "First",
            address = "42 MG Road",
            city = "Bengaluru",
            state = "Karnataka",
            pincode = "560001",
            firstShop = true,
        };
        using var created = await client.PostAsJsonAsync("/api/shops", profile);
        created.EnsureSuccessStatusCode();
        var result = await created.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new("Bearer", result.GetProperty("accessToken").GetString());
        using var retry = await client.PostAsJsonAsync("/api/shops", profile);
        retry.EnsureSuccessStatusCode();
        var resumed = await retry.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(result.GetProperty("activeShopId").GetGuid(), resumed.GetProperty("activeShopId").GetGuid());
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Single(await db.Shops.ToListAsync());
        Assert.Single(await db.ShopMemberships.ToListAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DisplacingASessionOnlyEndsItsCentralBindingWhenDifferent(bool resume)
    {
        using var priorReply = await _factory.SignInAsync(Email);
        var prior = await priorReply.Content.ReadFromJsonAsync<JsonElement>();
        Accounts.ResumeCentralSession = resume;
        using var freshReply = await _factory.SignInAsync(Email);
        var fresh = await freshReply.Content.ReadFromJsonAsync<JsonElement>();
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(prior.GetProperty("refreshToken").GetString()!));
        using var client = _factory.CreateClient();
        using var revoke = await client.PostAsJsonAsync("/api/auth/token/revoke", new
        {
            refreshTokenHash = Base64Url.EncodeToString(digest),
            replacedBySessionId = fresh.GetProperty("sessionId").GetGuid(),
        });
        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", prior.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Me)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", fresh.GetProperty("accessToken").GetString());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Me)).StatusCode);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(resume ? 0 : 1, await db.Set<AccountTombstone>().CountAsync());
    }

    [Fact]
    public async Task SigningOutAlsoClosesSiblingRowsSharingThatCentralSession()
    {
        using var initial = await _factory.SignInAsync(Email);
        var previous = await initial.Content.ReadFromJsonAsync<JsonElement>();
        Accounts.ResumeCentralSession = true;
        using var sibling = await SignedInAsync();
        Accounts.ResumeCentralSession = false;
        using var independent = await SignedInAsync();
        using var signOut = await sibling.PostAsJsonAsync("/api/auth/token/revoke", new
        {
            refreshToken = previous.GetProperty("refreshToken").GetString(),
        });
        Assert.Equal(HttpStatusCode.NoContent, signOut.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await sibling.GetAsync(Me)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await independent.GetAsync(Me)).StatusCode);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Single(await db.AuthSessions.Where(s => s.RevokedAt == null).ToListAsync());
        Assert.Single(await db.AuthSessions.Where(s => s.RevocationReason == "signed-out").ToListAsync());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OwnerVerificationHintReflectsSessionProofAcrossRefresh(bool strong)
    {
        using var session = await _factory.SignInAsync(Email, "Asha", strong);
        var auth = await session.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(strong, auth.GetProperty("ownerVerified").GetBoolean());
        using var client = _factory.CreateClient();
        var refreshToken = auth.GetProperty("refreshToken").GetString();
        using var refresh = await client.PostAsJsonAsync("/api/auth/token/refresh", new { refreshToken });
        refresh.EnsureSuccessStatusCode();
        var rotated = await refresh.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(strong, rotated.GetProperty("ownerVerified").GetBoolean());
    }

    [Fact]
    public async Task FirstShopEntryLinksTheAccountButIssuesNoSessionUntilStrongProofReturns()
    {
        using var browser = await SyntheticAccounts.BrowserAsync(_factory);
        browser.DefaultRequestHeaders.Add("X-Retail-Entry", "first-shop");
        var (tabSecret, path) = await Accounts.StartAsync(browser, "Asha", Email, mfa: false);
        await SyntheticAccounts.CallbackAsync(browser, path);
        using var response = await browser.PostAsJsonAsync("/api/identity/complete", new { tabSecret });
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("second-factor-needed", body.GetProperty("outcome").GetString());
        Assert.False(body.TryGetProperty("session", out var weak) && weak.ValueKind != JsonValueKind.Null);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userId = body.GetProperty("userId").GetGuid();
        Assert.Equal(userId, (await db.Set<AccountLink>().SingleAsync()).UserId);
        Assert.False(await db.AuthSessions.AnyAsync());
        Assert.False(await db.Shops.AnyAsync());

        (tabSecret, path) = await Accounts.StartAsync(browser, "Asha", Email, flow: BrowserFlow.GuidedWeb);
        await SyntheticAccounts.CallbackAsync(browser, path);
        using var returned = await browser.PostAsJsonAsync("/api/identity/complete", new { tabSecret });
        var verified = await returned.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(userId, verified.GetProperty("userId").GetGuid());
        Assert.True(verified.GetProperty("session").GetProperty("ownerVerified").GetBoolean());
        Assert.Single(await db.AuthSessions.ToListAsync());
    }

    [Fact]
    public async Task OrdinarySignInDoesNotGrantAuthorityAndOwnerRequiresTwoSteps()
    {
        using var client = await SignedInAsync(mfa: false);
        var shop = new { name = "Owner", address = "42 MG Road", city = "Bengaluru", state = "Karnataka", pincode = "560001" };
        using var refused = await client.PostAsJsonAsync("/api/shops", shop);
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        var problem = await refused.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Account.SecondFactorNeeded", problem.GetProperty("title").GetString());
        Assert.Equal("Account.SecondFactorNeeded", problem.GetProperty("code").GetString());
        using var strong = await SignedInAsync();
        using var created = await strong.PostAsJsonAsync("/api/shops", shop);
        created.EnsureSuccessStatusCode();
        using var signIn = await Accounts.CompleteAsync(_factory, "Asha", Email, mfa: false);
        await AssertOutcomeAsync(signIn, "second-factor-needed");
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Single(await db.Shops.ToListAsync());
        Assert.Equal(2, await db.AuthSessions.CountAsync());
        Assert.NotNull((await db.Set<AccountLink>().SingleAsync()).ProtectionAcknowledgedAt);
    }

    [Fact]
    public async Task FreshRequestsAreLocalAndConcurrentStaleEvidenceUsesOneProviderCall()
    {
        using var client = await SignedInAsync();
        var calls = Accounts.StatusCalls;
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Me)).StatusCode);
        Assert.Equal(calls, Accounts.StatusCalls);
        await ExpireEvidenceAsync();
        Accounts.StatusDelay = TimeSpan.FromMilliseconds(250);
        var replies = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => client.GetAsync(Me)));
        Assert.All(replies, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Equal(calls + 1, Accounts.StatusCalls);
        await ExpireEvidenceAsync();
        Accounts.Unavailable = true;
        using var paused = await client.GetAsync(Me);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, paused.StatusCode);
        Assert.NotNull(paused.Headers.RetryAfter);
        Accounts.Unavailable = false;
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(Me)).StatusCode);
    }

    [Fact]
    public async Task RevocationBetweenCallbackAndCompletionFencesThePendingSession()
    {
        using var browser = await SyntheticAccounts.BrowserAsync(_factory);
        var (tabSecret, path) = await Accounts.StartAsync(browser, "Asha", Email);
        await SyntheticAccounts.CallbackAsync(browser, path);
        Assert.True(await DeliverAsync(Batch(1, "SessionRevoked", new { sid = Accounts.Sid })));
        using var completion = await browser.PostAsJsonAsync("/api/identity/complete", new { tabSecret });
        await AssertOutcomeAsync(completion, "restart");
        using var scope = _factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users.AnyAsync());
    }

    [Fact]
    public async Task DisableAndEnableNeverReviveOldSessionsAndClosureRetiresTheLink()
    {
        using var one = await SignedInAsync();
        using var two = await SignedInAsync();
        var disabled = Batch(1, "AccountDisabled", new { revision = 2 });
        Assert.True(await DeliverAsync(disabled));
        Accounts.Revision = 2;
        using var denied = await Accounts.CompleteAsync(_factory, "Asha", Email);
        await SyntheticAccounts.AssertDeniedAsync(denied);
        Assert.Equal(HttpStatusCode.Unauthorized, (await one.GetAsync(Me)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await two.GetAsync(Me)).StatusCode);
        Assert.True(await DeliverAsync(Batch(2, "AccountEnabled", new { revision = 2 })));
        Assert.True(await DeliverAsync(disabled));
        Assert.Equal(HttpStatusCode.Unauthorized, (await one.GetAsync(Me)).StatusCode);
        using var next = await SignedInAsync();
        Assert.True(await DeliverAsync(Batch(3, "AccountClosed", new { revision = 3 })));
        Assert.True(await DeliverAsync(Batch(4, "AccountEnabled", new { revision = 4 })));
        Accounts.Revision = 4;
        using var closed = await Accounts.CompleteAsync(_factory, "Asha", Email);
        await SyntheticAccounts.AssertDeniedAsync(closed);
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True((await context.Set<AccountLink>().SingleAsync()).Retired);
    }

    [Fact]
    public async Task ANewerSecurityFloorDoesNotSuppressAnEarlierEnableWhenAGapCloses()
    {
        using var session = await SignedInAsync();
        Assert.True(await DeliverAsync(Batch(1, "AccountDisabled", new { revision = 2 })));
        Assert.True(await DeliverAsync(Batch(3, "SecurityRevisionChanged", new { revision = 4 })));
        Assert.True(await DeliverAsync(Batch(2, "AccountEnabled", new { revision = 3 })));
        Accounts.Revision = 4;
        using var fresh = await SignedInAsync();
        Assert.Equal(HttpStatusCode.OK, (await fresh.GetAsync(Me)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync(Me)).StatusCode);
        Assert.True(await DeliverAsync(Batch(5, "AccountDisabled", new { revision = 5 })));
        Assert.True(await DeliverAsync(Batch(4, "AccountEnabled", new { revision = 4 })));
        Accounts.Revision = 5;
        using var denied = await Accounts.CompleteAsync(_factory, "Asha", Email);
        await SyntheticAccounts.AssertDeniedAsync(denied);
    }

    [Fact]
    public async Task GapAppliesRevocationImmediatelyAndConflictingPositionIsQuarantined()
    {
        using var client = await SignedInAsync();
        var revoked = Batch(2, "SessionRevoked", new { sid = Accounts.Sid });
        Assert.True(await DeliverAsync(revoked));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync(Me)).StatusCode);
        Assert.True(await DeliverAsync(revoked));
        Assert.False(await DeliverAsync(Batch(2, "ProfileChanged", new { profileVersion = 3 })));
        using var refused = await Accounts.CompleteAsync(_factory, "Asha", Email);
        await AssertOutcomeAsync(refused, "unavailable");
    }

    [Theory]
    [InlineData("ContactChanged")]
    [InlineData("VerificationWithdrawn")]
    public async Task ContactChangeRequiresANewSignInAndPreservesTheMerchant(string kind)
    {
        using var first = await SignedInAsync();
        Assert.True(await DeliverAsync(Batch(1, kind, new { contactVersion = 2 })));
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.GetAsync(Me)).StatusCode);
        using var stale = await Accounts.CompleteAsync(_factory, "Asha", Email);
        await SyntheticAccounts.AssertDeniedAsync(stale);
        const string replacement = "new@example.test";
        Accounts.ChangeEmail(Email, replacement);
        using var signed = await _factory.SignInAsync(replacement, "Updated Name");
        using var scope = _factory.Services.CreateScope();
        var user = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users.SingleAsync();
        Assert.Equal(replacement, user.Email);
        Assert.True(user.IsEmailVerified);
        Assert.Equal("Updated", user.FirstName);
    }

    [Fact]
    public async Task LogoutNoticeIsSpentOnceAndRevokesOnlyTheNamedDevice()
    {
        using var first = await SignedInAsync();
        var notice = new Logout(Issuer, "retail-web-local", 1, 2, "notice", [], Sid: Accounts.Sid);
        using var second = await SignedInAsync();
        using var scope = _factory.Services.CreateScope();
        var inbox = scope.ServiceProvider.GetRequiredService<IIdentityInbox>();
        Assert.True(await inbox.LogoutAsync(notice, default));
        Assert.True(await inbox.LogoutAsync(notice, default));
        Assert.False(await inbox.LogoutAsync(notice with { Sid = Accounts.Sid }, default));
        Assert.Equal(HttpStatusCode.Unauthorized, (await first.GetAsync(Me)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await second.GetAsync(Me)).StatusCode);
    }

    [Theory]
    [InlineData("android", true)]
    [InlineData("ios", true)]
    [InlineData("android", false)]
    public async Task AppReturnCodeIsBoundToItsInstallationAndCanBeSpentOnlyOnce(string channel, bool correctVerifier)
    {
        using var browser = await SyntheticAccounts.BrowserAsync(_factory);
        using var app = _factory.CreateClient();
        app.BaseAddress = browser.BaseAddress;
        var installationId = Guid.NewGuid();
        var verifier = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(verifier)));
        var request = new { channel, challenge, installationId, forceFresh = false };
        using var start = await app.PostAsJsonAsync("/api/identity/app/start", request);
        start.EnsureSuccessStatusCode();
        var attempt = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("attempt").GetString();
        using var bind = await browser.PostAsJsonAsync("/api/identity/app/bind", new { attempt });
        bind.EnsureSuccessStatusCode();
        var (tabSecret, callback) = await Accounts.StartAsync(browser, "Asha", Email, flow: BrowserFlow.App);
        await SyntheticAccounts.CallbackAsync(browser, callback);
        using var complete = await browser.PostAsJsonAsync("/api/identity/complete", new { tabSecret });
        var result = await complete.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("app-return", result.GetProperty("outcome").GetString());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("session").ValueKind);
        var link = new Uri(result.GetProperty("returnUrl").GetString()!);
        Assert.Equal("/app-return/" + channel, link.AbsolutePath);
        var returnCode = link.Fragment[1..];
        var body = new { attempt, returnCode, verifier = correctVerifier ? verifier : challenge, installationId };
        using var finish = await app.PostAsJsonAsync("/api/identity/app/complete", body);
        await AssertOutcomeAsync(finish, correctVerifier ? "signed-in" : "restart");
        using var replay = await app.PostAsJsonAsync("/api/identity/app/complete", new { attempt, returnCode, verifier, installationId });
        await AssertOutcomeAsync(replay, "restart");
    }

    private async Task<HttpClient> SignedInAsync(bool mfa = true)
    {
        using var session = await _factory.SignInAsync(Email, "Asha", mfa);
        var auth = await session.Content.ReadFromJsonAsync<JsonElement>();
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", auth.GetProperty("accessToken").GetString());
        return client;
    }

    private async Task ExpireEvidenceAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.AuthSessions.ExecuteUpdateAsync(set => set.SetProperty(s => s.StatusVerifiedAt, DateTimeOffset.UtcNow.AddMinutes(-6)));
    }

    private Delivery Batch(long position, string type, object payload) =>
        new(Issuer, "retail", 1, 2,
            [new LifecycleEvent(Guid.NewGuid().ToString("D"), position, 1, Accounts.Subject, type, 1,
                JsonSerializer.SerializeToElement(payload))]);

    private async Task<bool> DeliverAsync(Delivery batch)
    {
        using var scope = _factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IIdentityInbox>().CommitAsync(batch, default);
    }

    private static async Task AssertOutcomeAsync(HttpResponseMessage response, string expected)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(expected, result.GetProperty("outcome").GetString());
        Assert.Equal(expected == "signed-in", result.GetProperty("session").ValueKind == JsonValueKind.Object);
    }
}
