using System.Net.Http.Json;
using System.Text.Json;
using Sankrav.Retail.Shared.Contracts.V1;
using static Sankrav.Retail.Admin.Integration.Tests.AccessStatusFixture;

namespace Sankrav.Retail.Admin.Integration.Tests;

public sealed class AccountOwnershipTests(LicensingPostgreSqlFixture database) : IClassFixture<LicensingPostgreSqlFixture>
{
    [Fact]
    public async Task DeletionReviewResolvesOnlyTheRequestedMerchantAndReturnsNoBillingDetails()
    {
        await using var fixture = await EntitlementDeliveryFixture.StartAsync(database);
        var owner = await SignInAsync(fixture.Hosts);
        var other = await SignInAsync(fixture.Hosts);
        Assert.False(await OwnsAsync(fixture, owner.UserId));
        await CreateAccountAsync(owner.Client);
        Assert.True(await OwnsAsync(fixture, owner.UserId));
        Assert.False(await OwnsAsync(fixture, other.UserId));
    }

    private static async Task<bool> OwnsAsync(EntitlementDeliveryFixture fixture, Guid userId)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new AccountOwnershipV1(userId), EntitlementSnapshotsV1.Json);
        using var request = await fixture.Transport.SignedAsync(
            bytes, fixture.AuthClock, merchant: true, path: AccountOwnershipV1.Path);
        using var response = await fixture.LicensingApi.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, body.EnumerateObject().Count());
        Assert.Equal(userId, body.GetProperty("merchantUserId").GetGuid());
        return body.GetProperty("isOwner").GetBoolean();
    }
}
