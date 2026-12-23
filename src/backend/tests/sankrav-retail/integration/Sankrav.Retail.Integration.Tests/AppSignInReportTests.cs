using System.Buffers.Text;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sankrav.Identity.Client;
using Sankrav.Retail.Infrastructure.Account;

namespace Sankrav.Retail.Integration.Tests;

[Collection(IntegrationTestGroup.Name)]
public sealed class AppSignInReportTests(PostgreSqlTestFixture fixture) : PublisherTestHost(fixture)
{
    [Theory]
    [InlineData("ios", false)]
    [InlineData("android", false)]
    [InlineData("android", true)]
    public async Task OnlyTheInstallationCompletingOnItsOriginalGenerationCanReportSmoke(string channel, bool rotate)
    {
        await using var factory = CreateSut();
        var runtime = factory.Services.GetRequiredService<IdentityRuntime>();
        var assigned = factory.Services.GetRequiredService<AssignedAccount>();
        Publisher.Assign(1);
        await runtime.RefreshAsync(default);
        var accounts = factory.Services.GetRequiredService<SyntheticAccounts>();
        using var browser = await SyntheticAccounts.BrowserAsync(factory);
        using var app = factory.CreateClient();
        app.BaseAddress = browser.BaseAddress;
        var installationId = Guid.NewGuid();
        var verifier = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(verifier)));
        var request = new { channel, challenge, installationId, forceFresh = false };
        using var start = await app.PostAsJsonAsync("/api/identity/app/start", request);
        var attempt = (await start.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("attempt").GetString();
        using var bind = await browser.PostAsJsonAsync("/api/identity/app/bind", new { attempt });
        bind.EnsureSuccessStatusCode();
        var (tabSecret, path) = await accounts.StartAsync(browser, "Asha", "asha@example.test", flow: BrowserFlow.App);
        await SyntheticAccounts.CallbackAsync(browser, path);
        using var staged = await browser.PostAsJsonAsync("/api/identity/complete", new { tabSecret });
        var result = await staged.Content.ReadFromJsonAsync<JsonElement>();
        var url = new Uri(result.GetProperty("returnUrl").GetString()!);
        Assert.Equal(PublisherStub.Origin + "/app-return/" + channel, url.GetLeftPart(UriPartial.Path));
        await assigned.ReportAsync(default);
        Assert.Empty(Publisher.Passed);
        if (rotate)
        {
            Publisher.Assign(2);
            await runtime.RefreshAsync(default);
        }

        var finish = new { attempt, returnCode = url.Fragment[1..], verifier, installationId };
        using var response = await app.PostAsJsonAsync("/api/identity/app/complete", finish);
        var reply = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(rotate ? "restart" : "signed-in", reply.GetProperty("outcome").GetString());
        await assigned.ReportAsync(default);
        Assert.Equal(rotate ? Array.Empty<long>() : [1L], Publisher.Passed);
    }
}
