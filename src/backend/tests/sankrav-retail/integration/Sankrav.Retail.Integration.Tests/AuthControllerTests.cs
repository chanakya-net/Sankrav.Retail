using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Sankrav.Retail.Integration.Tests;

[Collection("Integration Tests")]
public sealed class AuthControllerTests(PostgreSqlTestFixture fixture) : IAsyncLifetime, IDisposable
{
    private readonly ApiWebApplicationFactory _factory = new(fixture);

    public async ValueTask InitializeAsync() => await _factory.InitializeAsync();
    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    private HttpClient CreateClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false
    });

    private static string UniqueEmail() => $"auth-{Guid.NewGuid():N}@test.com";
    [Fact]
    public async Task RefreshToken_WithValidToken_Returns200WithRotatedToken()
    {
        using var client = CreateClient();
        var registerResponse = await client.SignInAsync(UniqueEmail(), "Test User");
        var registerBody = await registerResponse.Content.ReadFromJsonAsync<JsonElement>();
        var originalRefreshToken = registerBody.GetProperty("refreshToken").GetString()!;

        var response = await client.PostAsJsonAsync("/api/auth/token/refresh", new
        {
            refreshToken = originalRefreshToken
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("accessToken").GetString()));
        Assert.NotEqual(originalRefreshToken, body.GetProperty("refreshToken").GetString());
    }

    [Fact]
    public async Task RefreshToken_WithInvalidToken_Returns401()
    {
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/token/refresh", new
        {
            refreshToken = "invalid-refresh-token"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task RevokeToken_WithValidToken_Returns204()
    {
        using var client = CreateClient();
        var registerResponse = await client.SignInAsync(UniqueEmail(), "Test User");
        var body = await registerResponse.Content.ReadFromJsonAsync<JsonElement>();
        var refreshToken = body.GetProperty("refreshToken").GetString()!;

        var response = await client.PostAsJsonAsync("/api/auth/token/revoke", new { refreshToken });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task RevokeToken_ThenRefresh_Returns401()
    {
        using var client = CreateClient();
        var registerResponse = await client.SignInAsync(UniqueEmail(), "Test User");
        var body = await registerResponse.Content.ReadFromJsonAsync<JsonElement>();
        var refreshToken = body.GetProperty("refreshToken").GetString()!;

        await client.PostAsJsonAsync("/api/auth/token/revoke", new { refreshToken });
        var response = await client.PostAsJsonAsync("/api/auth/token/refresh", new { refreshToken });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/auth/login")]
    [InlineData("/api/auth/account-deletion-requests")]
    [InlineData("/api/auth/email-change/confirm")]
    [InlineData("/api/auth/email-change/request")]
    [InlineData("/api/auth/enrollment/email/confirm")]
    [InlineData("/api/auth/enrollment/email/request")]
    [InlineData("/api/auth/password-reset/confirm")]
    [InlineData("/api/auth/password-reset/request")]
    [InlineData("/api/auth/phone/change/confirm")]
    [InlineData("/api/auth/phone/change/request")]
    [InlineData("/api/auth/phone/enrollment/confirm")]
    [InlineData("/api/auth/phone/enrollment/request")]
    [InlineData("/api/auth/phone/login/confirm")]
    [InlineData("/api/auth/phone/login/request")]
    [InlineData("/api/auth/reauthenticate")]
    [InlineData("/api/users/me/change-password")]
    [InlineData("/api/invitations/820fc8ae-250c-42aa-9c81-3f1a39976413/accept")]
    [InlineData("/api/invitations/820fc8ae-250c-42aa-9c81-3f1a39976413/onboarding/complete")]
    [InlineData("/api/invitations/820fc8ae-250c-42aa-9c81-3f1a39976413/onboarding/context")]
    [InlineData("/internal/identity/events")]
    [InlineData("/internal/identity/backchannel-logout")]
    [InlineData("/api/auth/login/external")]
    [InlineData("/api/auth/login/external/init")]
    [InlineData("/api/auth/login/external/callback")]
    public async Task LegacyCredentialsAndPrivateReceivers_AreNotPublic(string path)
    {
        using var client = CreateClient();

        var response = await client.PostAsJsonAsync(path, new { provider = 1, token = "token", code = "code", state = "state" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/api/auth/phone/availability")]
    [InlineData("/api/auth/sign-in-methods")]
    [InlineData("/auth/google/callback?code=123")]
    [InlineData("/auth/facebook/callback?code=456")]
    public async Task ProviderCallbackRelays_AreGone(string path)
    {
        using var client = CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);
    }
}
