using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace Sankrav.Retail.Integration.Tests;

[Collection(IntegrationTestGroup.Name)]
public sealed class AccountBrowserProtocolTests(PostgreSqlTestFixture fixture) : IAsyncLifetime
{
    private const string Root = "/api/identity/";
    private const string Email = "asha@example.test";
    private readonly ApiWebApplicationFactory _factory = new(fixture);
    private SyntheticAccounts Accounts => _factory.Services.GetRequiredService<SyntheticAccounts>();
    private static string RandomToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
    public ValueTask InitializeAsync() => _factory.InitializeAsync();
    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task WrongTabCannotTakeTheProofAndSuccessfulCompletionCannotBeReplayed()
    {
        using var browser = await SyntheticAccounts.BrowserAsync(_factory);
        var (tabSecret, path) = await Accounts.StartAsync(browser, "Asha", Email);
        await SyntheticAccounts.CallbackAsync(browser, path);
        using var wrong = await browser.PostAsJsonAsync(Root + "complete", new { tabSecret = RandomToken() });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        using var correct = await browser.PostAsJsonAsync(Root + "complete", new { tabSecret });
        Assert.Equal("signed-in", (await correct.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("outcome").GetString());
        using var replay = await browser.PostAsJsonAsync(Root + "complete", new { tabSecret });
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        using var callbackReplay = await browser.GetAsync(path);
        Assert.Equal("/login?error=identity", callbackReplay.Headers.Location?.OriginalString);
        Assert.Equal(1, Accounts.StatusCalls);
    }

    [Theory]
    [InlineData("state")]
    [InlineData("issuer")]
    [InlineData("duplicate")]
    public async Task InvalidCallbackCannotCreateOrExposeASession(string failure)
    {
        using var browser = await SyntheticAccounts.BrowserAsync(_factory);
        var (tabSecret, path) = await Accounts.StartAsync(browser, "Asha", Email);
        var callback = failure switch
        {
            "state" => path.Replace("state=", "state=bad", StringComparison.Ordinal),
            "issuer" => path.Replace("accounts.", "other.", StringComparison.Ordinal),
            _ => path + "&code=another",
        };
        using var rejected = await browser.GetAsync(callback);
        Assert.Equal(HttpStatusCode.SeeOther, rejected.StatusCode);
        Assert.Equal("/login?error=identity", rejected.Headers.Location?.OriginalString);
        using var completion = await browser.PostAsJsonAsync(Root + "complete", new { tabSecret });
        Assert.Equal(HttpStatusCode.Unauthorized, completion.StatusCode);
        Assert.Equal(0, Accounts.StatusCalls);
    }

    [Fact]
    public async Task MissingCsrfAndWrongOriginAreRejectedBeforeStartingOrBinding()
    {
        using var browser = await SyntheticAccounts.BrowserAsync(_factory);
        browser.DefaultRequestHeaders.Remove("X-CSRF");
        foreach (var path in new[] { "start", "invitation", "complete", "app/bind" })
        {
            using var response = await browser.PostAsJsonAsync(Root + path, new { attempt = RandomToken() });
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        browser.DefaultRequestHeaders.Remove("Origin");
        browser.DefaultRequestHeaders.Add("Origin", "https://another.test");
        using var crossOrigin = await browser.PostAsJsonAsync(Root + "start", new { tabDigest = RandomToken(), returnPage = "/login" });
        Assert.Equal(HttpStatusCode.BadRequest, crossOrigin.StatusCode);
        Assert.Equal(0, Accounts.StatusCalls);
    }
}
