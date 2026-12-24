using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Sankrav.Retail.Api.Account;
using Sankrav.Identity.Client;
using Sankrav.Retail.Infrastructure.Account;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Integration.Tests;

[Collection(IntegrationTestGroup.Name)]
public sealed class AccountDeliveryDuringOutageTests(PostgreSqlTestFixture fixture) : PublisherTestHost(fixture)
{
    [Fact]
    public async Task BackgroundScopeGetsRealPackageClientsAndCredentialsFromOneGeneration()
    {
        await using var factory = CreateSut();
        var registrations = new ServiceCollection();
        registrations.AddLogging();
        // The HTTP fixture normally replaces protocol calls with SyntheticAccounts. Exercise the original registrations here.
        registrations.AddAccounts(
            factory.Services.GetRequiredService<IConfiguration>(),
            factory.Services.GetRequiredService<IHostEnvironment>());
        registrations.AddHttpClient("SankravBinding").ConfigurePrimaryHttpMessageHandler(() => Publisher);
        await using var services = registrations.BuildServiceProvider(validateScopes: true);
        var runtime = services.GetRequiredService<IdentityRuntime>();
        await using var empty = services.CreateAsyncScope();
        var failure = Assert.Throws<IdentityClientException>(() => empty.ServiceProvider.GetRequiredService<IProductIdentityClient>());
        Assert.True(ProviderCall.Transient(failure));
        Publisher.Assign(1);
        await runtime.RefreshAsync(default);
        await using var scope = services.CreateAsyncScope();
        var worker = scope.ServiceProvider;
        var first = worker.GetRequiredService<IProductIdentityClient>();
        var original = Assert.Single(runtime.Active);
        Assert.Same(original.ProductClient, first);
        Publisher.Assign(2);
        await runtime.RefreshAsync(default);
        Assert.Same(original.Invitations, worker.GetRequiredService<IInvitationClient>());
        var options = worker.GetRequiredService<IOptions<IdentityClientOptions>>().Value;
        Assert.Equal(original.Generation, options.BindingGeneration);
        var source = worker.GetRequiredService<IIdentityCredentialSource>();
        Assert.False(string.IsNullOrEmpty(await source.GetAsync(options.CredentialReferences.Signals, default)));
        await using var fresh = services.CreateAsyncScope();
        Assert.Same(Assert.Single(runtime.Active).ProductClient, fresh.ServiceProvider.GetRequiredService<IProductIdentityClient>());
    }

    [Fact]
    public async Task MissingBindingKeepsLocalExpiryAndDelaysSignOutUntilActivation()
    {
        await using var factory = CreateSut();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO account_attempts(handle,expires) VALUES('old',now()-interval '1 hour'),('live',now()+interval '1 hour');
            INSERT INTO account_terminations(issuer,subject,sid,due) VALUES({PublisherStub.Issuer},'person','sid',now());
            """);
        var maintenance = scope.ServiceProvider.GetRequiredService<AccountMaintenance>();
        await maintenance.RunAsync(default);
        Assert.Equal("live", await db.Database.SqlQuery<string>($"SELECT handle AS \"Value\" FROM account_attempts").SingleAsync());
        Assert.Equal(0, await db.Database.SqlQuery<int>($"SELECT attempts AS \"Value\" FROM account_terminations").SingleAsync());
        Publisher.Assign(1);
        await factory.Services.GetRequiredService<IdentityRuntime>().RefreshAsync(default);
        await maintenance.RunAsync(default);
        Assert.True(await db.Database
            .SqlQuery<bool>($"SELECT finished_at IS NOT NULL AS \"Value\" FROM account_terminations").SingleAsync());
    }

    [Fact]
    public async Task OnlySignOutsDeliveredBeforeTheRetentionPeriodAreForgotten()
    {
        await using var factory = CreateSut();
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO account_terminations(issuer,subject,sid,due,failed,finished_at) VALUES
                ({PublisherStub.Issuer},'person','delivered-long-ago',NULL,false,now()-interval '38 days'),
                ({PublisherStub.Issuer},'person','delivered-recently',NULL,false,now()-interval '36 days'),
                ({PublisherStub.Issuer},'person','refused',NULL,true,NULL),
                ({PublisherStub.Issuer},'person','waiting',now()-interval '38 days',false,NULL);
            """);

        await scope.ServiceProvider.GetRequiredService<AccountMaintenance>().RunAsync(default);

        Assert.Equal(
            ["delivered-recently", "refused", "waiting"],
            await db.Database.SqlQuery<string>($"SELECT sid AS \"Value\" FROM account_terminations ORDER BY sid").ToListAsync());
    }

    [Fact]
    public async Task RefusedSmokeDoesNotBlockLinkDeliveryAndRetriesOnTheNextPass()
    {
        await using var factory = CreateSut();
        Publisher.Assign(1);
        await factory.Services.GetRequiredService<IdentityRuntime>().RefreshAsync(default);
        using var signIn = await factory.SignInAsync("person@example.test");
        Publisher.Failure = HttpStatusCode.Forbidden;
        await using var scope = factory.Services.CreateAsyncScope();
        var maintenance = scope.ServiceProvider.GetRequiredService<AccountMaintenance>();
        await maintenance.RunAsync(default);
        Assert.Empty(Publisher.Passed);
        var accounts = factory.Services.GetRequiredService<SyntheticAccounts>();
        Assert.Equal("LinkEstablished", Assert.Single(accounts.Signals).Type);
        Publisher.Failure = null;
        await maintenance.RunAsync(default);
        Assert.Equal([1L], Publisher.Passed);
        Assert.Single(accounts.Signals);
    }
}
