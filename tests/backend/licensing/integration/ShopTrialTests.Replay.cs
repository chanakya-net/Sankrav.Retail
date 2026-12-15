using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Infrastructure.Billing;
using Sankrav.Retail.Shared.Contracts.V1;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Sankrav.Retail.Admin.Integration.Tests.AccessStatusFixture;

namespace Sankrav.Retail.Admin.Integration.Tests;

public sealed partial class ShopTrialTests
{
    [Fact]
    public async Task ReplayAndIdentityChangesKeepTheOriginalTrial()
    {
        using var transport = new LoseFirstDeliveryResponse();
        await using var fixture = await ShopTrialFixture.StartAsync(database, transport: inner =>
        {
            transport.InnerHandler = inner;
            return transport;
        });
        var owner = await SignInAsync(fixture.Hosts, ShopRole.Owner);
        var account = await CreateAccountAsync(owner.Client);
        await fixture.LinkAsync(account, owner.UserId, owner);
        var operation = fixture.Accept();
        var applied = await StartAndWaitAsync(owner, operation);
        Assert.Equal("Applied", applied.Status);
        Assert.True(transport.Dropped);
        Assert.Equal(1L, await fixture.CountAsync("shop_trial_inbox"));
        Assert.Equal(2L, await fixture.CountAsync("shop_trial_delivery_uses"));
        using var replay = await owner.Client.PostAsJsonAsync(Path(owner.ShopId), operation);
        Assert.Equal(applied, await replay.Content.ReadFromJsonAsync<ShopTrialOperationV1>());
        using var changed = await owner.Client.PostAsJsonAsync(
            Path(owner.ShopId),
            operation with { PolicyRevision = operation.PolicyRevision + 1 });
        Assert.Equal(HttpStatusCode.Conflict, changed.StatusCode);

        var successor = await SignInAsync(fixture.Hosts, ShopRole.Owner, owner.ShopId);
        await RevokeOwnerAsync(fixture.Hosts, owner);
        using var revoked = await owner.Client.PostAsJsonAsync(Path(owner.ShopId), operation);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        var freshIdentity = await ChangeVerifiedEmailAsync(fixture.Hosts, successor);
        var newAccount = await CreateAccountAsync(freshIdentity.Client, "New Evaluation Account");
        Assert.NotEqual(account, newAccount);
        fixture.Hosts.StatusClock.Now = applied.EndsAt;
        var repeat = await StartAndWaitAsync(freshIdentity, fixture.Accept());
        Assert.Equal("AlreadyUsed", repeat.Reason);
        Assert.Equal(1L, await fixture.CountAsync("trial_history"));
        Assert.Equal(account, await LicensingPostgreSqlFixture.ReadScalarAsync(fixture.LicensingOwner,
            $"SELECT account_id FROM public.trial_history WHERE shop_id = '{owner.ShopId:D}'"));
    }

    [Fact]
    public async Task ConcurrentDrainsDeliverEachTrialConsentOnce()
    {
        using var transport = new HoldFirstDelivery();
        try
        {
            await using var fixture = await ShopTrialFixture.StartAsync(database, transport: inner =>
            {
                transport.InnerHandler = inner;
                return transport;
            });
            var owner = await SignInAsync(fixture.Hosts, ShopRole.Owner);
            var account = await CreateAccountAsync(owner.Client);
            await fixture.LinkAsync(account, owner.UserId, owner);
            var operation = fixture.Accept();

            using var post = await owner.Client.PostAsJsonAsync(Path(owner.ShopId), operation);
            Assert.True(post.IsSuccessStatusCode, await post.Content.ReadAsStringAsync());

            var firstDrain = DrainAsync(owner);
            await transport.WaitUntilEnteredAsync();

            // Overlapping drains while the first delivery holds the advisory lock must not send duplicate deliveries.
            await DrainAsync(owner);
            await Task.Delay(TimeSpan.FromMilliseconds(100));

            transport.Release();
            await firstDrain;

            var applied = await WaitAsync(owner, operation.OperationKey);
            Assert.Equal("Applied", applied.Status);
            Assert.Equal(1, transport.Deliveries);
            Assert.Equal(1L, await fixture.CountAsync("shop_trial_inbox"));
            Assert.Equal(1L, await fixture.CountAsync("shop_trial_delivery_uses"));
        }
        finally
        {
            transport.Release();
        }
    }

    private static async Task DrainAsync(Merchant owner)
    {
        await using var scope = owner.Services!.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TrialActivationDelivery>().DrainAsync(CancellationToken.None);
    }

    private static async Task<Merchant> ChangeVerifiedEmailAsync(Hosts hosts, Merchant merchant)
    {
        var email = BillingAccountsFixture.UniqueEmail();
        await using var db = MerchantDb(hosts);
        var user = await db.Users.SingleAsync(row => row.Id == merchant.UserId);
        user.VerifyEmail(email);
        await db.SaveChangesAsync();
        merchant.Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            await BillingDelegationTests.LoginAsync(merchant.Client, email));
        return merchant with { Email = email };
    }

    private static Task RevokeOwnerAsync(Hosts hosts, Merchant owner) => LicensingPostgreSqlFixture.ExecuteAsync(
        hosts.MerchantDb, $"""
        UPDATE public.shop_memberships SET role = 'Manager', authority_version = authority_version + 1
        WHERE shop_id = '{owner.ShopId:D}' AND user_id = '{owner.UserId:D}'
        """);

    private sealed class HoldFirstDelivery : DelegatingHandler
    {
        private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _deliveries;
        internal int Deliveries => Volatile.Read(ref _deliveries);

        internal Task WaitUntilEnteredAsync() => _entered.Task.WaitAsync(TimeSpan.FromSeconds(10));

        internal void Release() => _release.TrySetResult();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri?.AbsolutePath == ShopTrialsV1.DeliveryPath &&
                Interlocked.Increment(ref _deliveries) == 1)
            {
                _entered.TrySetResult();
                await _release.Task.WaitAsync(ct);
            }

            return await base.SendAsync(request, ct);
        }
    }

    private sealed class LoseFirstDeliveryResponse : DelegatingHandler
    {
        private int _deliveries;
        internal bool Dropped { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var response = await base.SendAsync(request, ct);
            if (request.RequestUri?.AbsolutePath == ShopTrialsV1.DeliveryPath && response.IsSuccessStatusCode &&
                Interlocked.Increment(ref _deliveries) == 1)
            {
                response.Dispose();
                Dropped = true;
                throw new HttpRequestException("Local fixture dropped one committed acknowledgement.");
            }
            return response;
        }
    }
}
