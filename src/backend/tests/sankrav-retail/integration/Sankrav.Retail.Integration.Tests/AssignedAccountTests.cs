using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Sankrav.Identity.AspNetCore;
using Sankrav.Identity.Client;
using Sankrav.Identity.Contracts;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Infrastructure.Account;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Integration.Tests;

[Collection(IntegrationTestGroup.Name)]
public sealed class AssignedAccountTests(PostgreSqlTestFixture fixture) : PublisherTestHost(fixture)
{
    [Fact]
    public async Task BeforeActivationOnlyProbesSucceedAndBothClientsGetSafeUnavailable()
    {
        await using var factory = CreateSut();
        var runtime = factory.Services.GetRequiredService<IdentityRuntime>();
        using var browser = factory.CreateClient(new() { BaseAddress = new Uri(PublisherStub.Origin), AllowAutoRedirect = false });
        using var callback = new HttpRequestMessage(HttpMethod.Head, "/api/identity/callback");
        Assert.Equal(HttpStatusCode.NoContent, (await browser.SendAsync(callback)).StatusCode);
        foreach (var path in new[] { "/internal/identity/events", "/internal/identity/backchannel-logout" })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(path)).StatusCode);
            var probe = await factory.Server.SendAsync(http =>
            {
                http.Connection.LocalPort = 8081;
                http.Request.Scheme = "https";
                http.Request.Host = HostString.FromUriComponent(new Uri(PublisherStub.Receiver));
                http.Request.Path = path;
                http.Request.Method = HttpMethods.Head;
            });
            Assert.Equal(204, probe.Response.StatusCode);
        }

        using var bootstrap = await browser.GetAsync("/api/identity/bootstrap");
        await AssertUnavailableAsync(bootstrap);
        foreach (var path in new[] { "start", "invitation", "complete", "app/start", "app/complete" })
        {
            using var response = await browser.PostAsJsonAsync("/api/identity/" + path, new { });
            await AssertUnavailableAsync(response);
        }

        Publisher.Assign(0);
        await runtime.RefreshAsync(default);
        Assert.Empty(runtime.Active);
        using var pending = await browser.GetAsync("/api/identity/bootstrap");
        await AssertUnavailableAsync(pending);
        Publisher.Assign(1, "other-web-local");
        await runtime.RefreshAsync(default);
        using var unrelated = await browser.GetAsync("/api/identity/bootstrap");
        await AssertUnavailableAsync(unrelated);
    }

    [Theory]
    [InlineData("sankrav-retail", "sankrav-retail-web", true)]
    [InlineData("sankrav-retail", "retail-web-dev", false)]
    [InlineData("retail", "sankrav-retail-web", false)]
    [InlineData("sankrav-retail", "sankrav-retail-web-other", false)]
    [InlineData("other", "sankrav-retail-web", false)]
    public async Task OnlyMatchingRegistrationPairsCanBootstrap(string product, string client, bool accepted)
    {
        await using var factory = CreateSut();
        Publisher.Assign(1, client, product);
        var runtime = factory.Services.GetRequiredService<IdentityRuntime>();
        await runtime.RefreshAsync(default);
        Assert.Single(runtime.Active);
        using var browser = factory.CreateClient(new() { BaseAddress = new Uri(PublisherStub.Origin) });
        using var response = await browser.GetAsync("/api/identity/bootstrap");
        if (!accepted)
        {
            await AssertUnavailableAsync(response);
            return;
        }

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bootstrap = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(PublisherStub.Issuer, bootstrap.GetProperty("accountPortal").GetString());
        Assert.False(string.IsNullOrWhiteSpace(bootstrap.GetProperty("csrf").GetString()));
    }

    [Fact]
    public async Task HostedRegistrationRejectsAnIdentityIssuedForTheLocalClient()
    {
        await using var factory = CreateSut();
        Publisher.Assign(1, "sankrav-retail-web", "sankrav-retail");
        await factory.Services.GetRequiredService<IdentityRuntime>().RefreshAsync(default);
        var accounts = factory.Services.GetRequiredService<SyntheticAccounts>();
        accounts.Audience = "retail-web-local";
        using var response = await accounts.CompleteAsync(factory, "Identity test user", "temporary@identity-test.invalid");
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("restart", result.GetProperty("outcome").GetString());
        Assert.Empty(Publisher.Passed);
        Assert.Empty(accounts.Signals);
    }

    [Theory]
    [InlineData("retail", "retail-web-local")]
    [InlineData("sankrav-retail", "sankrav-retail-web")]
    public async Task FirstShopMfaSignInReportsSmokeSendsLinkAndAcceptsClosureWithoutAShop(string product, string client)
    {
        await using var factory = CreateSut();
        var services = factory.Services;
        var assigned = services.GetRequiredService<AssignedAccount>();
        Publisher.Assign(1, client, product);
        await services.GetRequiredService<IdentityRuntime>().RefreshAsync(default);
        Assert.Equal(client, assigned.Current?.ClientId);
        var accounts = services.GetRequiredService<SyntheticAccounts>();
        using var browser = await SyntheticAccounts.BrowserAsync(factory);
        browser.DefaultRequestHeaders.Add("X-Retail-Entry", "first-shop");
        accounts.Audience = client;
        var (tabSecret, path) = await accounts.StartAsync(browser, "Identity test user", "temporary@identity-test.invalid");
        await SyntheticAccounts.CallbackAsync(browser, path);
        await assigned.ReportAsync(default);
        Assert.Empty(Publisher.Passed);
        using var completed = await browser.PostAsJsonAsync("/api/identity/complete", new { tabSecret });
        var result = await completed.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("signed-in", result.GetProperty("outcome").GetString());
        Assert.Equal(JsonValueKind.Object, result.GetProperty("session").ValueKind);
        Assert.Equal(JsonValueKind.Null, result.GetProperty("shopId").ValueKind);
        await assigned.ReportAsync(default);
        await assigned.ReportAsync(default);
        Assert.Equal([1L], Publisher.Passed);

        await AssertLinkAndClosureAsync(services, accounts, product);
    }

    private static async Task AssertLinkAndClosureAsync(IServiceProvider services, SyntheticAccounts accounts, string product)
    {
        await using var scope = services.CreateAsyncScope();
        var worker = scope.ServiceProvider;
        await worker.GetRequiredService<AccountMaintenance>().RunAsync(default);
        var signal = Assert.Single(accounts.Signals);
        Assert.Equal("LinkEstablished", signal.Type);
        Assert.Equal(accounts.Subject, signal.Sub);
        var closed = new LifecycleEvent(Guid.NewGuid().ToString("D"), 1, 1, signal.Sub, "AccountClosed", 1,
            JsonSerializer.SerializeToElement(new { revision = 2 }));
        var batch = new Delivery(PublisherStub.Issuer, product, 1, 2, [closed]);
        Assert.True(await worker.GetRequiredService<IIdentityInbox>().CommitAsync(batch, default));
        var db = worker.GetRequiredService<ApplicationDbContext>();
        var link = await db.Set<AccountLink>().AsNoTracking().SingleAsync();
        Assert.NotNull(link.LinkAcknowledgedAt);
        Assert.True(link.Retired);
        Assert.True((await db.Users.AsNoTracking().SingleAsync()).CentrallyBlocked);
        Assert.NotNull((await db.AuthSessions.AsNoTracking().SingleAsync()).RevokedAt);
        Assert.False(await db.ShopMemberships.AnyAsync());
    }

    [Fact]
    public async Task RotationKeepsScopedCredentialsConsistentAndNeedsANewSignInAfterAnOutage()
    {
        await using var factory = CreateSut();
        var services = factory.Services;
        var runtime = services.GetRequiredService<IdentityRuntime>();
        var assigned = services.GetRequiredService<AssignedAccount>();
        Publisher.Assign(1);
        await runtime.RefreshAsync(default);
        await using var first = services.CreateAsyncScope();
        var old = first.ServiceProvider.GetRequiredService<IdentityRuntimeConnection>();
        using var signIn = await factory.SignInAsync("person@example.test");
        Publisher.Failure = HttpStatusCode.ServiceUnavailable;
        await Assert.ThrowsAsync<IdentityClientException>(() => assigned.ReportAsync(default));
        Publisher.Failure = null;
        Publisher.Assign(2);
        await runtime.RefreshAsync(default);
        await assigned.ReportAsync(default);
        assigned.SignedIn(old);
        await assigned.ReportAsync(default);
        Assert.Empty(Publisher.Passed);
        Assert.Equal(1, first.ServiceProvider.GetRequiredService<IOptions<IdentityClientOptions>>().Value.BindingGeneration);
        await using var second = services.CreateAsyncScope();
        var next = second.ServiceProvider;
        var options = next.GetRequiredService<IOptions<IdentityClientOptions>>().Value;
        Assert.Equal(2, options.BindingGeneration);
        var source = next.GetRequiredService<IIdentityCredentialSource>();
        Assert.False(string.IsNullOrEmpty(await source.GetAsync(options.CredentialReferences.Signals, default)));
        Assert.NotSame(first.ServiceProvider.GetRequiredService<IIdentityCredentialSource>(), source);
        using var renewed = await factory.SignInAsync("person@example.test");
        await assigned.ReportAsync(default);
        Assert.Equal([2L], Publisher.Passed);
    }

    [Fact]
    public async Task RuntimeEndpointsKeepRetailPathsClassificationAndCsrf()
    {
        await using var factory = CreateSut();
        Publisher.Assign(1);
        await factory.Services.GetRequiredService<IdentityRuntime>().RefreshAsync(default);
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();
        var routes = endpoints.Where(e => e.RoutePattern.RawText?.Contains("/identity/", StringComparison.Ordinal) == true).ToList();
        Assert.Equal(13, routes.Count);
        foreach (var route in routes)
        {
            var path = Sankrav.Retail.Tests.Integration.RouteInventoryRows.CanonicalPath(route.RoutePattern);
            var receiver = path.StartsWith("/internal/identity/", StringComparison.Ordinal);
            Assert.True(receiver || path.StartsWith("/api/identity/", StringComparison.Ordinal));
            var expected = receiver ? LicenceAction.InternalService : LicenceAction.Authentication;
            Assert.Equal(expected, route.Metadata.GetMetadata<LicenceActionAttribute>()?.Action);
        }

        using var browser = await SyntheticAccounts.BrowserAsync(factory);
        browser.DefaultRequestHeaders.Remove("X-CSRF");
        foreach (var path in new[] { "start", "invitation", "complete" })
        {
            using var direct = await browser.PostAsJsonAsync("/auth/identity/" + path, new { });
            Assert.Equal(HttpStatusCode.NotFound, direct.StatusCode);
            using var publicRoute = await browser.PostAsJsonAsync("/api/identity/" + path, new { });
            Assert.Equal(HttpStatusCode.Forbidden, publicRoute.StatusCode);
        }
    }

    private static async Task AssertUnavailableAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.NotNull(response.Headers.RetryAfter);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Account.AccessUnavailable", result.GetProperty("code").GetString());
        Assert.Equal(503, result.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(result.GetProperty("traceId").GetString()));
    }
}
