using System.Data.Common;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Sankrav.Identity.AspNetCore;
using Sankrav.Identity.Contracts;

namespace Sankrav.Retail.Integration.Tests;

[Collection(IntegrationTestGroup.Name)]
public sealed class AccountQueryBudgetTests(PostgreSqlTestFixture fixture, ITestOutputHelper output)
{
    [Fact]
    public async Task FreshEvidenceRequiresOnlyOneLiveSessionReadAndNoProviderCheck()
    {
        var commands = new Commands();
        await using var host = new ApiWebApplicationFactory(fixture, services => services.AddSingleton<IInterceptor>(commands));
        await host.InitializeAsync();
        using var client = host.CreateClient();
        using var browser = await SyntheticAccounts.BrowserAsync(host);
        var provider = host.Services.GetRequiredService<SyntheticAccounts>();
        var (tabSecret, callback) = await provider.StartAsync(browser, "Test Owner", "budget@example.test");
        await SyntheticAccounts.CallbackAsync(browser, callback);
        commands.Reset();
        using var login = await browser.PostAsJsonAsync("/api/identity/complete", new { tabSecret });
        login.EnsureSuccessStatusCode();
        var session = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("session");
        var completion = commands.Count;
        Assert.Equal(1, provider.StatusCalls);

        commands.Reset();
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
        using var request = await client.GetAsync("/api/shops/me");
        request.EnsureSuccessStatusCode();
        var ordinary = commands.Count;
        Assert.Equal(1, commands.SessionReads);
        Assert.Equal(1, provider.StatusCalls);

        commands.Reset();
        var refreshToken = session.GetProperty("refreshToken").GetString();
        using var refresh = await browser.PostAsJsonAsync("/api/auth/token/refresh", new { refreshToken });
        refresh.EnsureSuccessStatusCode();
        var rotation = commands.Count;
        Assert.Equal(1, provider.StatusCalls);

        commands.Reset();
        using var scope = host.Services.CreateScope();
        var inbox = scope.ServiceProvider.GetRequiredService<IIdentityInbox>();
        var items = new[] { Event(1, provider.Subject), Event(2, provider.Subject) };
        Assert.True(await inbox.CommitAsync(new Delivery("https://accounts.sankrav.test:8443", "retail", 1, 2, items), default));
        Assert.Equal(1, commands.BatchInserts);
        Assert.Equal(1, provider.StatusCalls);
        output.WriteLine("Completion {0}, ordinary {1}, refresh {2}, two events {3}", completion, ordinary, rotation, commands.Count);
        Assert.InRange(completion, 1, 22);
        Assert.InRange(ordinary, 1, 5);
        Assert.InRange(rotation, 1, 16);
        Assert.InRange(commands.Count, 1, 14);
    }

    [Fact]
    public async Task MeasureWarmReturningAccountCompletionsWithLocalStatus()
    {
        await using var host = new ApiWebApplicationFactory(fixture);
        await host.InitializeAsync();
        using var browser = await SyntheticAccounts.BrowserAsync(host);
        var provider = host.Services.GetRequiredService<SyntheticAccounts>();
        var samples = new List<double>();
        const int warmup = 3;
        for (var index = 0; index < warmup + 25; index++)
        {
            var (tabSecret, callback) = await provider.StartAsync(browser, "Test Owner", "timing@example.test");
            await SyntheticAccounts.CallbackAsync(browser, callback);
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            using var reply = await browser.PostAsJsonAsync("/api/identity/complete", new { tabSecret });
            var duration = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            reply.EnsureSuccessStatusCode();
            Assert.Equal("signed-in", (await reply.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("outcome").GetString());
            if (index >= warmup)
            {
                samples.Add(duration);
            }
        }

        samples.Sort();
        var p95 = samples[(int)Math.Ceiling(samples.Count * 0.95) - 1];
        output.WriteLine("Account completion with synthetic status, {0} samples, p95 {1:F2} ms", samples.Count, p95);
        // Opt in on an idle machine. Shared CI runs many PostgreSQL databases concurrently.
        if (Environment.GetEnvironmentVariable("RETAIL_MEASURE_ACCOUNT") == "1")
        {
            Assert.True(p95 < 150, $"Account completion p95 was {p95:F2} ms");
        }
    }

    private static LifecycleEvent Event(int position, string subject) =>
        new(Guid.NewGuid().ToString("D"), position, 1, subject, "ProfileChanged", 1,
            JsonSerializer.SerializeToElement(new { profileVersion = position + 1 }));

    private sealed class Commands : DbCommandInterceptor
    {
        internal int Count { get; private set; }
        internal int SessionReads { get; private set; }
        internal int BatchInserts { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData data, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            Count++;
            if (command.CommandText.Contains("FROM auth_sessions", StringComparison.Ordinal))
            {
                SessionReads++;
            }
            if (command.CommandText.Contains("INSERT INTO account_event_inbox", StringComparison.Ordinal))
            {
                BatchInserts++;
            }
            return ValueTask.FromResult(result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData data, InterceptionResult<int> result, CancellationToken ct = default)
        {
            Count++;
            return ValueTask.FromResult(result);
        }

        internal void Reset()
        {
            Count = 0;
            SessionReads = 0;
            BatchInserts = 0;
        }
    }
}
