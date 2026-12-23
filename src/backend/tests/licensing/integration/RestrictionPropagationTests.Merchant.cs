using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using static Sankrav.Retail.Admin.Integration.Tests.AccessStatusFixture;

namespace Sankrav.Retail.Admin.Integration.Tests;

public sealed partial class RestrictionPropagationTests
{
#pragma warning disable CA1506 // Keep the existing fixture, setup and assertions together.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InvitationUsesTargetAccountWithOppositeOrAbsentActiveShop(bool withOppositeShop)
#pragma warning restore CA1506
    {
        await using var fixture = await EntitlementDeliveryFixture.StartAsync(database,
            businessClock: new BillingDelegationClock { Now = BillingAccountsFixture.WholeSecondNow() });
        var restricted = await CreateTradingShopAsync(fixture.Hosts);
        var permitted = await CreateTradingShopAsync(fixture.Hosts);
        var account = await LinkAsync(fixture, restricted);
        await LinkAsync(fixture, permitted);
        await fixture.DrainAsync(source: true);
        await EnrollAsync(fixture, restricted, permitted);
        using var admin = await SignInSecurityAsync(fixture);
        await ApplySuspensionAsync(admin, account, "Account", null, "Security");
        await fixture.DrainAsync(source: true);

        var actor = withOppositeShop
            ? await SignInAsync(fixture.Hosts, ShopRole.Staff, permitted.ShopId)
            : await SignInAsync(fixture.Hosts);
        var blockedOffer = await SeedInvitationAsync(fixture, restricted, actor);
        var allowedOffer = await SeedInvitationAsync(fixture, permitted, actor);
        using var blocked = await AcceptInvitationAsync(actor, blockedOffer);
        await SyntheticAccounts.AssertDeniedAsync(blocked);

        if (withOppositeShop)
        {
            // Add an existing membership in the restricted shop so the same identity can choose it.
            await using var db = MerchantDb(fixture.Hosts);
            db.ShopMemberships.Add(ShopMembership.Create(restricted.ShopId, actor.UserId, ShopRole.Staff, false));
            await db.SaveChangesAsync();
            using var switched = await actor.Client.PostAsJsonAsync("/api/shops/switch", new { shopId = restricted.ShopId });
            Assert.True(switched.StatusCode == HttpStatusCode.OK, await switched.Content.ReadAsStringAsync());
            var token = (await switched.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString();
            actor.Client.DefaultRequestHeaders.Authorization = new("Bearer", token);
            // A fresh invitation cannot be accepted by an active member. Remove the previous
            // membership after switching so only the restricted shop is active at admission.
            var prior = await db.ShopMemberships.SingleAsync(m => m.UserId == actor.UserId && m.ShopId == permitted.ShopId);
            prior.ChangeAuthority(ShopRole.Staff, MembershipStatus.Removed);
            await db.SaveChangesAsync();
        }

        using var accepted = await AcceptInvitationAsync(actor, allowedOffer);
        var result = await accepted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("joined", result.GetProperty("outcome").GetString());
        Assert.Equal(JsonValueKind.Null, result.GetProperty("session").ValueKind);
        Assert.Equal(actor.UserId, result.GetProperty("userId").GetGuid());
        Assert.Equal(permitted.ShopId, result.GetProperty("shopId").GetGuid());
        await AssertJoinedSignInAsync(actor, permitted.ShopId);
        await using var verify = MerchantDb(fixture.Hosts);
        Assert.Null((await verify.Set<ShopInvitation>().SingleAsync(row => row.Id == blockedOffer)).AcceptedAt);
        Assert.NotNull((await verify.Set<ShopInvitation>().SingleAsync(row => row.Id == allowedOffer)).AcceptedAt);
    }

    [Fact]
    public async Task TradingSuspensionSeparatesStatusOnlyRemovalFromRoleExpansion()
    {
        await using var fixture = await EntitlementDeliveryFixture.StartAsync(database,
            businessClock: new BillingDelegationClock { Now = BillingAccountsFixture.WholeSecondNow() });
        var shop = await CreateTradingShopAsync(fixture.Hosts);
        var account = await LinkAsync(fixture, shop);
        var member = await SignInAsync(fixture.Hosts, ShopRole.Staff, shop.ShopId);
        await fixture.DrainAsync(source: true);
        await EnrollAsync(fixture, shop);
        using var admin = await SignInSecurityAsync(fixture);
        await ApplySuspensionAsync(admin, account, "Account", null, "Trading");
        await fixture.DrainAsync(source: true);
        await using var db = MerchantDb(fixture.Hosts);
        var version = await db.ShopMemberships.Where(row => row.ShopId == shop.ShopId && row.UserId == member.UserId)
            .Select(row => row.AuthorityVersion).SingleAsync();
        var path = $"/api/shops/{shop.ShopId:D}/members/{member.UserId:D}";

        using var expansion = await shop.Client.PatchAsJsonAsync(
            path,
            new { role = "Manager", status = "Active", expectedVersion = version });
        Assert.Equal(HttpStatusCode.Forbidden, expansion.StatusCode);
        Assert.Equal("Licence.TradingRestricted", await CatalogueAdminFixture.CodeAsync(expansion));
        using var removal = await shop.Client.PatchAsJsonAsync(path, new { role = "Staff", status = "Removed", expectedVersion = version });
        Assert.True(removal.StatusCode == HttpStatusCode.OK, await removal.Content.ReadAsStringAsync());
        var actual = await db.ShopMemberships.SingleAsync(row => row.ShopId == shop.ShopId && row.UserId == member.UserId);
        Assert.Equal(MembershipStatus.Removed, actual.Status);
        Assert.Equal(ShopRole.Staff, actual.Role);
        Assert.Equal(version + 1, actual.AuthorityVersion);
    }

    [Fact]
    public async Task CustomerStatusReportsEnforcementOnlyInTheEnrolledShopAtTheEffectiveInstant()
    {
        await using var fixture = await EntitlementDeliveryFixture.StartAsync(database,
            businessClock: new BillingDelegationClock { Now = BillingAccountsFixture.WholeSecondNow() });
        var enrolled = await CreateTradingShopAsync(fixture.Hosts);
        var observeOnly = await CreateTradingShopAsync(fixture.Hosts);
        var account = await LinkAsync(fixture, enrolled, observeOnly);
        await fixture.DrainAsync(source: true);
        await EnrollAsync(fixture, enrolled);
        using var admin = await SignInSecurityAsync(fixture);
        var effective = fixture.Hosts.Fixture.Clock.Now.AddSeconds(10);
        await ApplySuspensionAsync(admin, account, "Account", null, "Security", effective);
        await fixture.DrainAsync(source: true);
        await fixture.DrainAsync(source: false);

        using (var before = await ShopStatusAsync(enrolled.Client, enrolled.ShopId))
        {
            var status = await before.Content.ReadFromJsonAsync<JsonElement>();
            Assert.False(status.TryGetProperty("enforcedSuspensionMode", out _));
        }

        fixture.Hosts.Fixture.Clock.Now = effective;
        await AssertCustomerEnforcementAsync(enrolled, false);
        await AssertCustomerEnforcementAsync(observeOnly, true);
        await AssertLegacySecurityAsync(enrolled);
        await AssertReadableAsync(observeOnly);
    }

    private static async Task AssertCustomerEnforcementAsync(Merchant shop, bool observeOnly)
    {
        using var response = await ShopStatusAsync(shop.Client, shop.ShopId);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var status = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(observeOnly, status.GetProperty("observeOnly").GetBoolean());
        Assert.Equal("Applied", status.GetProperty("entitlementSynchronization").GetString());
        Assert.Equal("Security", status.GetProperty("suspension").GetProperty("mode").GetString());
        var enforced = status.TryGetProperty("enforcedSuspensionMode", out var mode);
        Assert.Equal(!observeOnly, enforced);
        if (enforced)
        {
            Assert.Equal("Security", mode.GetString());
        }
    }

    private static async Task<Guid> SeedInvitationAsync(
        EntitlementDeliveryFixture fixture,
        Merchant shop,
        Merchant actor)
    {
        await using var db = MerchantDb(fixture.Hosts);
        var membership = await db.ShopMemberships.SingleAsync(row => row.ShopId == shop.ShopId && row.UserId == shop.UserId);
        var now = fixture.Hosts.Fixture.Clock.Now;
        var offer = ShopInvitation.Create(shop.ShopId, actor.Email, ShopRole.Staff, shop.UserId,
            membership.AuthorityVersion, now.AddDays(1), now);
        db.Add(offer);
        await db.SaveChangesAsync();
        return offer.Id;
    }

    private static async Task AssertJoinedSignInAsync(Merchant actor, Guid shopId)
    {
        var factory = AccountTestSession.Factory(actor.Client);
        var synthetic = factory.Services.GetRequiredService<SyntheticAccounts>();
        using var browser = await SyntheticAccounts.BrowserAsync(factory);
        var (tabSecret, path) = await synthetic.StartAsync(browser, "Billing Fixture", actor.Email);
        await SyntheticAccounts.CallbackAsync(browser, path);
        browser.DefaultRequestHeaders.Add("X-Retail-Joined-User", actor.UserId.ToString("D"));
        browser.DefaultRequestHeaders.Add("X-Retail-Joined-Shop", shopId.ToString("D"));
        using var response = await browser.PostAsJsonAsync("/api/identity/complete", new { tabSecret });
        response.EnsureSuccessStatusCode();
        var signedIn = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("signed-in", signedIn.GetProperty("outcome").GetString());
        Assert.Equal(shopId, signedIn.GetProperty("session").GetProperty("activeShopId").GetGuid());
    }

    private static async Task<HttpResponseMessage> AcceptInvitationAsync(Merchant actor, Guid invitationId)
    {
        var factory = AccountTestSession.Factory(actor.Client);
        var synthetic = factory.Services.GetRequiredService<SyntheticAccounts>();
        var handoff = await synthetic.HandoffAsync(factory, actor.Email, invitationId);
        return await synthetic.CompleteAsync(factory, "Billing Fixture", actor.Email, handoff);
    }
}
