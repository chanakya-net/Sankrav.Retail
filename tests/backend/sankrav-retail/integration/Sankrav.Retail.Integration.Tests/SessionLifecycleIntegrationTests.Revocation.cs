using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace Sankrav.Retail.Integration.Tests;

public sealed partial class SessionLifecycleIntegrationTests
{
    /// <summary>
    /// Re-enabling a suspended account restores the ability to sign in, not the devices that were
    /// signed in when it was suspended.
    /// </summary>
    [Fact]
    public async Task Reenable_DoesNotReviveRevokedSession()
    {
        using var client = Client();
        var email = Email();
        var auth = await EnrollAsync(client, email);
        var userId = auth.GetProperty("user").GetProperty("id").GetGuid();
        var accessToken = auth.GetProperty("accessToken").GetString()!;
        var refreshToken = auth.GetProperty("refreshToken").GetString()!;

        await WithUserAsync(userId, user => user.SetLoginEnabled(false));
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(client, HttpMethod.Get, "/api/shops/me", accessToken)).StatusCode);

        await WithUserAsync(userId, user => user.SetLoginEnabled(true));

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(client, HttpMethod.Get, "/api/shops/me", accessToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/auth/token/refresh", new { refreshToken })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.SignInAsync(email)).StatusCode);
    }

    [Fact]
    public async Task DisabledAccount_SignInAndRefreshDenied()
    {
        using var client = Client();
        var email = Email();
        var auth = await EnrollAsync(client, email);
        var userId = auth.GetProperty("user").GetProperty("id").GetGuid();
        var refreshToken = auth.GetProperty("refreshToken").GetString()!;

        await WithUserAsync(userId, user => user.SetLoginEnabled(false));

        var accounts = _factory.Services.GetRequiredService<SyntheticAccounts>();
        using var denied = await accounts.CompleteAsync(_factory, "Test User", email);
        await SyntheticAccounts.AssertDeniedAsync(denied);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/auth/token/refresh", new { refreshToken })).StatusCode);
    }

    /// <summary>
    /// A database restored from before a recovery-epoch change hands back the sessions it held. They
    /// name the old epoch, so neither the access token nor the refresh credential is honoured and
    /// everyone authenticates again.
    /// </summary>
    [Fact]
    public async Task RestoredSession_FromAnotherRecoveryEpoch_IsRefused()
    {
        using var client = Client();
        var email = Email();
        var auth = await EnrollAsync(client, email);
        var userId = auth.GetProperty("user").GetProperty("id").GetGuid();
        var accessToken = auth.GetProperty("accessToken").GetString()!;
        var refreshToken = auth.GetProperty("refreshToken").GetString()!;

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.AuthSessions
                .Where(x => x.UserId == userId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.RecoveryEpoch, "0"));
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(client, HttpMethod.Get, "/api/shops/me", accessToken)).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/auth/token/refresh", new { refreshToken })).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await client.SignInAsync(email)).StatusCode);
    }

    private async Task WithUserAsync(Guid userId, Action<Sankrav.Retail.Domain.Entities.User> change)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.SingleAsync(x => x.Id == userId);
        change(user);
        await db.SaveChangesAsync();
    }

    // ── Ordinary sign-out ends the device ───────────────────────────────────────

    /// <summary>
    /// Signing out ends the device, not just the credential that renews it. Otherwise the owner's
    /// device list would fill with devices nobody is signed in on, and the token already in hand
    /// would keep working — which is exactly what someone leaving a shared terminal is avoiding.
    /// </summary>
    [Fact]
    public async Task SignOut_EndsTheDeviceSessionNotJustItsCredential()
    {
        using var deviceA = Client();
        using var deviceB = Client();
        var email = Email();
        var authA = await EnrollAsync(deviceA, email);
        var accessA = authA.GetProperty("accessToken").GetString()!;
        var authB = await LoginAsync(deviceB, email);
        var accessB = authB.GetProperty("accessToken").GetString()!;

        var signedOut = await deviceB.PostAsJsonAsync(
            "/api/auth/token/revoke",
            new { refreshToken = authB.GetProperty("refreshToken").GetString() });
        Assert.Equal(HttpStatusCode.NoContent, signedOut.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(deviceB, HttpMethod.Get, "/api/shops/me", accessB)).StatusCode);

        // Device A's own list no longer offers a device nobody is signed in on.
        var listed = await SendAsync(deviceA, HttpMethod.Get, "/api/users/me/sessions", accessA);
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        var sessions = (await listed.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList();
        var currentSession = Assert.Single(sessions);
        Assert.True(currentSession.GetProperty("isCurrent").GetBoolean());
    }

    // ── The default shop decides which shop opens next ──────────────────────────

    /// <summary>
    /// Saving a default has to change something: shop selection ranks most-recently-used above the
    /// default flag, so unless saving marks the chosen shop the preference would be a star next to
    /// a setting that never decides anything.
    /// </summary>
    [Fact]
    public async Task SetDefaultShop_DecidesWhichShopOpensOnTheNextSignIn()
    {
        using var client = Client();
        var email = Email();
        var auth = await EnrollAsync(client, email);
        var (firstShop, afterFirst) = await CreateShopAsync(client, auth.GetProperty("accessToken").GetString()!);
        var (secondShop, afterSecond) = await CreateShopAsync(client, await SignInAsync(client, email));
        Assert.NotEqual(firstShop, secondShop);

        // The device that created shop two is working there; the owner nominates shop one instead.
        var saved = await SendAsync(client, HttpMethod.Post, "/api/shops/default", afterSecond, new { shopId = firstShop });
        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        var preference = await saved.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(secondShop, preference.GetProperty("activeShopId").GetGuid());
        Assert.Equal(
            firstShop,
            preference.GetProperty(
                "shops").EnumerateArray().Single(x => x.GetProperty("isDefault").GetBoolean()).GetProperty("shopId").GetGuid());

        var next = await LoginAsync(client, email);
        Assert.Equal(firstShop, next.GetProperty("activeShopId").GetGuid());

        // The device that saved it is still working in shop two.
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/api/shops/me", afterSecond)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(client, HttpMethod.Get, "/api/shops/me", afterFirst)).StatusCode);
    }

    private static async Task<string> SignInAsync(HttpClient client, string email) =>
        (await LoginAsync(client, email)).GetProperty("accessToken").GetString()!;
}
