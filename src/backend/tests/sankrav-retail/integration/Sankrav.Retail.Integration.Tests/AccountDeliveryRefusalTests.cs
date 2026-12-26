using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Sankrav.Identity.Client;
using Sankrav.Retail.Infrastructure.Account;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Integration.Tests;

/// <summary>
/// Sankrav Account can turn away Retail's own credentials for a while. That says nothing about the
/// person, so shop creation and central sign-out must recover once the credentials are accepted.
/// </summary>
[Collection("Integration Tests")]
public sealed class AccountDeliveryRefusalTests(PostgreSqlTestFixture fixture) : IAsyncLifetime
{
    private const string Email = "asha@example.test";
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;
    private readonly ApiWebApplicationFactory _factory = new(fixture);

    private SyntheticAccounts Accounts => _factory.Services.GetRequiredService<SyntheticAccounts>();

    public ValueTask InitializeAsync() => _factory.InitializeAsync();

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task RepeatedCapacityRefusalsParkTheSignalWithoutAllowingShopCreation()
    {
        using var client = await SignedInAsync();
        Accounts.DeliveryRefusal = new IdentityClientException("unavailable", 503) { RetryAfterSeconds = 300 };
        await ExecuteAsync("UPDATE account_signals SET attempts=11,background_attempts=11");
        await RunWorkerAsync();
        Assert.Equal(new Delivery(12, true, false), await SignalAsync());
        Accounts.DeliveryRefusal = null;
        using var refused = await CreateShopAsync(client);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
        Assert.Single(Accounts.Signals);
    }

    [Theory]
    [InlineData(401, "invalid_client")]
    [InlineData(403, "invalid_client")]
    [InlineData(403, "local_access_denied")]
    public async Task ARefusedServiceCredentialDelaysShopCreationInsteadOfBlockingTheOwner(int status, string code)
    {
        using var client = await SignedInAsync();
        Accounts.DeliveryRefusal = new IdentityClientException(code, status);

        using var refused = await CreateShopAsync(client);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
        Assert.Equal(new Delivery(1, false, true), await SignalAsync());

        Accounts.DeliveryRefusal = null;
        using var created = await CreateShopAsync(client);
        created.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task TheWorkerDeliversARefusedSignalOnceCredentialsAreAccepted()
    {
        using var client = await SignedInAsync();
        Accounts.DeliveryRefusal = new IdentityClientException("invalid_client", 401);
        await RunWorkerAsync();
        Assert.Equal(new Delivery(1, false, true), await SignalAsync());

        Accounts.DeliveryRefusal = null;
        await ExecuteAsync("UPDATE account_signals SET due=now() WHERE due IS NOT NULL");
        await RunWorkerAsync();

        Assert.Equal(new Delivery(1, false, false), await SignalAsync());
    }

    [Fact]
    public async Task AnAnswerAboutTheSignalItselfStaysFailedAndLeavesTheWorkerQueue()
    {
        using var client = await SignedInAsync();
        Accounts.DeliveryRefusal = new IdentityClientException("invalid_proof", 409);
        await RunWorkerAsync();
        await RunWorkerAsync();

        Assert.Equal(new Delivery(1, true, false), await SignalAsync());
        Assert.Single(Accounts.Signals);
        using var refused = await CreateShopAsync(client);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, refused.StatusCode);
        Assert.True((await SignalAsync()).Failed);
    }

    [Fact]
    public async Task AnOwnerBlockedByAnEarlierRefusalRecoversOnTheNextAttempt()
    {
        using var client = await SignedInAsync();
        await ExecuteAsync("UPDATE account_signals SET attempts=1,due=NULL,failed=true");

        using var created = await CreateShopAsync(client);

        created.EnsureSuccessStatusCode();
        Assert.False((await SignalAsync()).Failed);
    }

    [Fact]
    public async Task ARefusedSignalForAClosedAccountIsNotRetried()
    {
        using var client = await SignedInAsync();
        await ExecuteAsync("UPDATE account_links SET retired=true");
        Accounts.DeliveryRefusal = new IdentityClientException("local_access_denied", 403);
        await RunWorkerAsync();

        Assert.Equal(new Delivery(1, true, false), await SignalAsync());
    }

    [Theory]
    [InlineData(401, "invalid_client", false)]
    [InlineData(403, "invalid_client", false)]
    [InlineData(403, "local_access_denied", true)]
    [InlineData(400, "invalid_proof", true)]
    public async Task ACentralSignOutIsRetriedUnlessTheSessionItselfIsUnknown(int status, string code, bool failed)
    {
        await ExecuteAsync(
            "INSERT INTO account_terminations(issuer,subject,sid,due) VALUES('https://accounts.sankrav.test:8443','person','sid',now())");
        Accounts.DeliveryRefusal = new IdentityClientException(code, status);

        await RunWorkerAsync();

        Assert.Equal(new Delivery(1, failed, !failed), await ReadAsync("account_terminations"));
    }

    private Task<Delivery> SignalAsync() => ReadAsync("account_signals");

    private async Task<Delivery> ReadAsync(string table)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
#pragma warning disable EF1002 // The table name is one of two constants above.
        return await db.Database.SqlQueryRaw<Delivery>(
            $"SELECT attempts AS attempts,failed AS failed,due IS NOT NULL AS queued FROM {table} ORDER BY due NULLS LAST LIMIT 1")
            .SingleAsync(Ct);
#pragma warning restore EF1002
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.ExecuteSqlRawAsync(sql, Ct);
    }

    private async Task RunWorkerAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AccountMaintenance>().RunAsync(Ct);
    }

    private async Task<HttpClient> SignedInAsync()
    {
        using var response = await _factory.SignInAsync(Email);
        var session = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
        return client;
    }

    private static Task<HttpResponseMessage> CreateShopAsync(HttpClient client) =>
        client.PostAsJsonAsync("/api/shops", new
        {
            name = "First",
            address = "42 MG Road",
            city = "Bengaluru",
            state = "Karnataka",
            pincode = "560001",
        }, Ct);

    private sealed record Delivery(int Attempts, bool Failed, bool Queued);
}
