using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Sankrav.Retail.Api.Controllers;
using Sankrav.Retail.Api.Middleware.RateLimiting;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Retail.Infrastructure.Options;
using Sankrav.Retail.Infrastructure.Services.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Xunit;

namespace Sankrav.Retail.Integration.Tests;

/// <summary>
/// The limiter over HTTP, with the shared PostgreSQL store behind it. Callers on different
/// addresses are simulated with <see cref="RateLimitTestPeers.Header"/>.
/// </summary>
[Collection("Integration Tests")]
public sealed partial class RateLimitIntegrationTests(PostgreSqlTestFixture fixture) : IAsyncLifetime, IDisposable
{

    private readonly ApiWebApplicationFactory _factory = new(fixture);

    public async ValueTask InitializeAsync() => await _factory.InitializeAsync();
    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    public void Dispose()
    {
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task StartAndInvitationShareOneAddressBudgetWithoutStoringRawIdentifiers()
    {
        using var scopeFactory = CreateRateLimitFactory();
        using var client = scopeFactory.CreateClient();
        client.BaseAddress = new Uri("https://retail.sankrav.test");
        const string address = "198.51.100.90";
        for (var i = 0; i < 30; i++)
        {
            using var response = await PostAsync(client, "/api/identity/start", new { }, address);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }
        using var blocked = await PostAsync(client, "/api/identity/invitation", new { }, address);
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.NotNull(blocked.Headers.RetryAfter);
        Assert.DoesNotContain(await ReadBucketsAsync(), bucket => bucket.Contains(address, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("2001:db8:1:2::", 1, "2001:db8:1:2:ffff::1", "2001:db8:1:3::1")]
    [InlineData("::ffff:198.51.100.91", 0, "198.51.100.91", "198.51.100.92")]
    public async Task SignInStartsShareOneBudgetPerIpv6NetworkOrIpv4Address(string peer, int step, string same, string other)
    {
        using var scopeFactory = CreateRateLimitFactory();
        using var client = scopeFactory.CreateClient();
        client.BaseAddress = new Uri("https://retail.sankrav.test");
        for (var i = 0; i < 30; i++)
        {
            var address = IPAddress.Parse(peer).GetAddressBytes();
            address[^1] += (byte)(i * step);
            using var response = await PostAsync(client, "/api/identity/start", new { }, new IPAddress(address).ToString());
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        using var blocked = await PostAsync(client, "/api/identity/start", new { }, same);
        using var allowed = await PostAsync(client, "/api/identity/start", new { }, other);

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, allowed.StatusCode);
    }

    [Fact]
    public async Task DefaultControllerAction_ShouldUseGlobalRateLimit()
    {
        using var scopeFactory = CreateRateLimitFactory();
        var client = scopeFactory.CreateClient();

        var first = await client.GetAsync("api/rate-limit-test/default");
        var second = await client.GetAsync("api/rate-limit-test/default");
        var third = await client.GetAsync("api/rate-limit-test/default");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal((HttpStatusCode)429, third.StatusCode);
    }

    [Fact]
    public async Task DisabledControllerAction_ShouldSkipGlobalRateLimit()
    {
        using var scopeFactory = CreateRateLimitFactory();
        var client = scopeFactory.CreateClient();

        for (int i = 0; i < 5; i++)
        {
            var response = await client.GetAsync("api/rate-limit-test/disabled");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task RateLimitedResponse_ShouldIncludeHeadersAndProblemDetails()
    {
        using var scopeFactory = CreateRateLimitFactory();
        var client = scopeFactory.CreateClient();

        await client.GetAsync("api/rate-limit-test/default");
        await client.GetAsync("api/rate-limit-test/default");
        var response = await client.GetAsync("api/rate-limit-test/default");

        Assert.Equal((HttpStatusCode)429, response.StatusCode);
        Assert.Equal("2", response.Headers.GetValues("X-RateLimit-Limit").Single());
        Assert.Equal("0", response.Headers.GetValues("X-RateLimit-Remaining").Single());
        Assert.Equal("180", response.Headers.GetValues("Retry-After").Single());
        Assert.True(response.Headers.Contains("X-RateLimit-Reset"));

        var problemDetails = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problemDetails);
        Assert.Equal("RateLimitExceeded", problemDetails.Title);
        Assert.Equal((int)HttpStatusCode.TooManyRequests, problemDetails.Status);
    }

    [Fact]
    public async Task DifferentQueryStrings_ShouldShareBucket()
    {
        using var scopeFactory = CreateRateLimitFactory();
        var client = scopeFactory.CreateClient();

        var first = await client.GetAsync("api/rate-limit-test/default?search=milk");
        var second = await client.GetAsync("api/rate-limit-test/default?search=bread");
        var third = await client.GetAsync("api/rate-limit-test/default?search=rice");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal((HttpStatusCode)429, third.StatusCode);
    }

    [Fact]
    public async Task Backoff_ShouldRemainActiveAfterLimitExceeded()
    {
        using var scopeFactory = CreateRateLimitFactory();
        var client = scopeFactory.CreateClient();

        await client.GetAsync("api/rate-limit-test/default");
        await client.GetAsync("api/rate-limit-test/default");
        var exceeded = await client.GetAsync("api/rate-limit-test/default");
        var blocked = await client.GetAsync("api/rate-limit-test/default");

        Assert.Equal((HttpStatusCode)429, exceeded.StatusCode);
        Assert.Equal((HttpStatusCode)429, blocked.StatusCode);
        Assert.Equal("180", blocked.Headers.GetValues("Retry-After").Single());
    }

    [Fact]
    public async Task DifferentRecordIds_ShareRouteBudget()
    {
        using var scopeFactory = CreateRateLimitFactory();
        var client = scopeFactory.CreateClient();

        var first = await client.GetAsync("api/rate-limit-test/items/1");
        var second = await client.GetAsync("api/rate-limit-test/items/2");
        var third = await client.GetAsync("api/rate-limit-test/items/3");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal((HttpStatusCode)429, third.StatusCode);
    }

    [Fact]
    public async Task UntrustedForwardedFor_DoesNotCreateFreshBucket()
    {
        using var scopeFactory = CreateRateLimitFactory(new()
        {
            ["Proxy:Enabled"] = "true",
            ["Proxy:KnownProxies:0"] = "10.0.0.1",
        });
        var client = scopeFactory.CreateClient();

        var spoofed = new List<HttpStatusCode>();
        foreach (var forged in new[] { "1.1.1.1", "2.2.2.2", "3.3.3.3" })
        {
            spoofed.Add((await GetAsync(client, "api/rate-limit-test/default", peer: "198.51.100.7", forwardedFor: forged)).StatusCode);
        }

        var viaProxyFirst = await GetAsync(client, "api/rate-limit-test/default", peer: "10.0.0.1", forwardedFor: "192.0.2.10");
        var viaProxySecond = await GetAsync(client, "api/rate-limit-test/default", peer: "10.0.0.1", forwardedFor: "192.0.2.11");
        var viaProxyThird = await GetAsync(client, "api/rate-limit-test/default", peer: "10.0.0.1", forwardedFor: "192.0.2.12");

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], spoofed);
        Assert.Equal(HttpStatusCode.OK, viaProxyFirst.StatusCode);
        Assert.Equal(HttpStatusCode.OK, viaProxySecond.StatusCode);
        Assert.Equal(HttpStatusCode.OK, viaProxyThird.StatusCode);
    }

    /// <summary>
    /// The deployed shape: Container Apps ingress in front of the web container's proxy, so two
    /// trusted hops, from addresses that are not published. Only the two right-most entries are
    /// read; whatever a caller writes to the left of them is not where it is counted from.
    /// </summary>
    [Fact]
    public async Task DeployedTrustModel_ForgedLeadingEntries_ShareBucket()
    {
        using var scopeFactory = CreateRateLimitFactory(new()
        {
            ["Proxy:Enabled"] = "true",
            ["Proxy:TrustAnyProxy"] = "true",
            ["Proxy:ForwardLimit"] = "2",
        });
        var client = scopeFactory.CreateClient();

        var statuses = new List<HttpStatusCode>();
        foreach (var forged in new[] { "1.1.1.1", "2.2.2.2", "3.3.3.3" })
        {
            statuses.Add(
                (await GetAsync(
                    client,
                    "api/rate-limit-test/default",
                    peer: "10.0.0.1",
                    forwardedFor: $"{forged}, 198.51.100.7, 10.0.0.2")).StatusCode);
        }

        var anotherBrowser = await GetAsync(
            client,
            "api/rate-limit-test/default",
            peer: "10.0.0.1",
            forwardedFor: "198.51.100.8, 10.0.0.2");

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], statuses);
        Assert.Equal(HttpStatusCode.OK, anotherBrowser.StatusCode);
    }

    [Fact]
    public async Task AuthBudgetStoreUnavailable_Returns503WithoutIssuance()
    {
        // Nothing listens on port 1: every acquisition fails to connect, as it would with the
        // database down.
        var unreachable = NpgsqlDataSource.Create(
            "Host=127.0.0.1;Port=1;Username=nobody;Password=nobody;Database=nothing;Timeout=1;Pooling=false");
        try
        {
            using var scopeFactory = CreateRateLimitFactory(configureServices: services =>
            {
                services.RemoveAll<IAtomicRateLimitStore>();
                services.AddSingleton<IAtomicRateLimitStore>(new PostgresRateLimitStore(
                    unreachable, Microsoft.Extensions.Options.Options.Create(new RateLimitStoreOptions { CommandTimeoutSeconds = 1 })));
            });
            var client = scopeFactory.CreateClient();
            client.BaseAddress = new Uri("https://retail.sankrav.test");
            using var login = await PostAsync(client, "/api/identity/start", new { }, "198.51.100.20");
            var business = await GetAsync(client, "api/rate-limit-test/default", peer: "198.51.100.20");

            Assert.Equal(HttpStatusCode.ServiceUnavailable, login.StatusCode);
            Assert.DoesNotContain("accessToken", await login.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
            Assert.Equal(HttpStatusCode.OK, business.StatusCode);
        }
        finally
        {
            await unreachable.DisposeAsync();
        }
    }
}

[ApiController]
[Route("api/rate-limit-test")]
public sealed class RateLimitTestController : ControllerBase
{
    [HttpGet("default")]
    public IActionResult Default() => Ok(new { Status = "ok" });

    [HttpGet("items/{id}")]
    public IActionResult Item(int id) => Ok(new { Id = id });

    [DisableRateLimit]
    [HttpGet("disabled")]
    public IActionResult Disabled() => Ok(new { Status = "ok" });
}
