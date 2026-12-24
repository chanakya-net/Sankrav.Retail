using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Security;
using Microsoft.Extensions.DependencyInjection;

namespace Sankrav.Retail.Integration.Tests;

public sealed partial class ProtectedHistoryAccessLicensingTests
{
    private const int AccessCheckRoundTripBudget = 9;

    [Fact]
    public async Task Response_access_check_stays_within_its_round_trip_budget()
    {
        await SharedPostgres.StartAsync();
        await using var relay = new RoundTripRelay(SharedPostgres.Container.Hostname, SharedPostgres.Container.GetMappedPublicPort(5432));
        using var key = RSA.Create(2048);
        using var host = CreateHost(key, runtimePooler: relay.Endpoint);
        await host.InitializeAsync();
        using var merchant = CreateClient(host);
        using var delivery = CreateClient(host);
        var shop = await CreateShopAsync(merchant);
        var grant = await BindAsync(shop);
        await DeliverAsync(delivery, key, grant);
        await EnforceAsync(shop);
        var token = new JwtSecurityToken(merchant.DefaultRequestHeaders.Authorization!.Parameter);
        var session = SessionClaims.TryRead(new ClaimsPrincipal(new ClaimsIdentity(
            [.. token.Claims, new Claim(ClaimTypes.NameIdentifier, token.Subject)])));
        Assert.NotNull(session);

        await using var scope = host.Services.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<ISuspensionAccessReader>();
        var delivered = 0;
        Task CountAsync(CancellationToken ct)
        {
            delivered++;
            return Task.CompletedTask;
        }

        Assert.Null(await reader.DeliverAsync(shop, session, CountAsync, Ct));
        relay.TakeRoundTrips();

        Assert.Null(await reader.DeliverAsync(shop, session, CountAsync, Ct));

        Assert.Equal(2, delivered);
        Assert.InRange(relay.TakeRoundTrips(), 1, AccessCheckRoundTripBudget);
    }
}
