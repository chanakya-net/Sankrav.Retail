using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Application.Features.Tills;
using Sankrav.Retail.Application.Features.Tills.Commands.OpenPersonalTill;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using static Sankrav.Retail.Integration.Tests.TillTestContext;

namespace Sankrav.Retail.Integration.Tests;

[Collection("Integration Tests")]
public sealed class TillPersonalSessionTests(PostgreSqlTestFixture fixture)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    [Fact]
    public async Task PersonalTill_StaffOpensWithoutCatalog_AllowsSameNameAcrossUsers_AndEnforcesOneOpenPerUser()
    {
        await using var db = await fixture.AcquireDatabaseAsync();
        var (shop, _, staffA, staffB) = await SeedAsync(db.MigratorConnectionString);
        await using var app = new TillTestContext(db.MigratorConnectionString);

        var sessionA = Success(await app.Lifecycle.OpenPersonalAsync(
            new(shop, staffA, "Counter 1", 500m, "open-a-1"),
            default));
        var sessionB = Success(await app.Lifecycle.OpenPersonalAsync(
            new(shop, staffB, "Counter 1", 300m, "open-b-1"),
            default));

        Assert.Equal("Counter 1", sessionA.TillName);
        Assert.Equal("Counter 1", sessionB.TillName);
        Assert.NotEqual(sessionA.TillId, sessionB.TillId);

        var secondOpen = await app.Lifecycle.OpenPersonalAsync(
            new(shop, staffA, "Counter 2", 100m, "open-a-2"),
            default);
        Assert.Equal("Till.CashierAlreadyOpen", secondOpen.FirstError.Code);

        var closedA = Success(await app.Lifecycle.CloseAsync(
            new(shop, staffA, sessionA.Id, 500m, null, sessionA.Version, "close-a-1"),
            default));
        Assert.Equal("Counter 1", closedA.Close!.TillName);

        var nextA = Success(await app.Lifecycle.OpenPersonalAsync(
            new(shop, staffA, "Counter 2", 750m, "open-a-3"),
            default));
        Assert.Equal(sessionA.TillId, nextA.TillId);
        Assert.Equal("Counter 2", nextA.TillName);

        var historicalA = Success(await app.Reads.SessionAsync(shop, staffA, sessionA.Id, 1, 20, default));
        Assert.Equal("Counter 1", historicalA.Session.TillName);
        Assert.Equal("Counter 1", historicalA.Session.Close!.TillName);
        Assert.Equal(2, await app.Db.Tills.CountAsync(x => x.ShopId == shop));
    }

    [Fact]
    public async Task PersonalTill_ManagerReadOnlyOnStaff_CanOperateOwn_AndOnlyOwnerReviewsOrClosesOthers()
    {
        await using var db = await fixture.AcquireDatabaseAsync();
        var (shop, owner, staff, _) = await SeedAsync(db.MigratorConnectionString);
        var manager = User.CreateWithEmail($"till-manager-{Guid.NewGuid():N}@example.test", "hash", "Shop", "Manager");
        await using var app = new TillTestContext(db.MigratorConnectionString);
        app.Db.AddRange(manager, ShopMembership.Create(shop, manager.Id, ShopRole.Manager, false));
        await app.Db.SaveChangesAsync();

        var staffSession = Success(await app.Lifecycle.OpenPersonalAsync(
            new(shop, staff, "Staff Counter", 1000m, "staff-open"),
            default));
        var managerSession = Success(await app.Lifecycle.OpenPersonalAsync(
            new(shop, manager.Id, "Manager Counter", 500m, "manager-open"),
            default));

        var allForManager = Success(await app.Reads.SessionsAsync(shop, manager.Id, null, null, (1, 20), default));
        Assert.Equal(2, allForManager.TotalCount);
        Assert.Equal(staffSession.Id, Success(await app.Reads.SessionAsync(shop, manager.Id, staffSession.Id, 1, 20, default)).Session.Id);

        Assert.Equal(
            "Till.CashierMismatch",
            (await app.Lifecycle.MoveAsync(
                new(shop, manager.Id, staffSession.Id, 1m, 50m, "assist", staffSession.Version, "mgr-move-staff"),
                default)).FirstError.Code);
        Assert.Equal(
            "Till.CashierMismatch",
            (await app.Lifecycle.MoveAsync(
                new(shop, owner, staffSession.Id, 1m, 50m, "owner assist", staffSession.Version, "owner-move-staff"),
                default)).FirstError.Code);
        Assert.Equal(
            "Till.CashierMismatch",
            (await app.Lifecycle.CloseAsync(
                new(shop, manager.Id, staffSession.Id, 1000m, "left early", staffSession.Version, "mgr-close-staff", "left early"),
                default)).FirstError.Code);

        var managerClosed = Success(await app.Lifecycle.CloseAsync(
            new(shop, manager.Id, managerSession.Id, 490m, "short ten", managerSession.Version, "mgr-close-own"),
            default));
        Assert.True(managerClosed.AwaitingReview);
        Assert.Equal(
            "Till.Forbidden",
            (await app.Lifecycle.ReviewAsync(
                new(shop, manager.Id, managerSession.Id, "self review", managerClosed.Version, "mgr-review-own"),
                default)).FirstError.Code);

        var ownerReviewed = Success(await app.Lifecycle.ReviewAsync(
            new(shop, owner, managerSession.Id, "owner checked", managerClosed.Version, "owner-review-mgr"),
            default));
        Assert.False(ownerReviewed.AwaitingReview);

        var ownerClosedStaff = Success(await app.Lifecycle.CloseAsync(
            new(shop, owner, staffSession.Id, 1000m, "staff left", staffSession.Version, "owner-close-staff", "staff left early"),
            default));
        Assert.Equal(TillSessionState.Closed, ownerClosedStaff.State);
    }

    [Fact]
    public async Task OverdueOwnSession_StaffCanCloseWithZeroVariance_OnlyOwnerCanCloseWithVariance()
    {
        await using var db = await fixture.AcquireDatabaseAsync();
        var (shop, owner, staffA, staffB) = await SeedAsync(db.MigratorConnectionString);
        await using var app = new TillTestContext(db.MigratorConnectionString);

        var exactSession = Success(await app.Lifecycle.OpenPersonalAsync(
            new(shop, staffA, "Counter A", 1000m, "open-overdue-a"),
            default));
        var varianceSession = Success(await app.Lifecycle.OpenPersonalAsync(
            new(shop, staffB, "Counter B", 1000m, "open-overdue-b"),
            default));
        app.Time.Now = app.Time.Now.AddDays(1);

        var refusedWithoutFlag = await app.Lifecycle.CloseAsync(
            new(shop, staffA, exactSession.Id, 1000m, "closed next morning", exactSession.Version, "overdue-no-flag"),
            default);
        Assert.Equal("Till.Overdue", refusedWithoutFlag.FirstError.Code);

        var closedExact = Success(await app.Lifecycle.CloseAsync(
            new(shop, staffA, exactSession.Id, 1000m, "closed next morning", exactSession.Version, "overdue-exact", FinalizeOverdue: true),
            default));
        Assert.True(closedExact.Close!.IsOverdue);
        Assert.False(closedExact.AwaitingReview);
        Assert.Equal(0m, closedExact.Close.Variance);

        var refusedVariance = await app.Lifecycle.CloseAsync(
            new(
                shop,
                staffB,
                varianceSession.Id,
                980m,
                "short twenty",
                varianceSession.Version,
                "overdue-variance-staff",
                FinalizeOverdue: true),
            default);
        Assert.Equal("Till.OverdueVarianceRequiresOwner", refusedVariance.FirstError.Code);

        var ownerFinalized = Success(await app.Lifecycle.CloseAsync(
            new(
                shop,
                owner,
                varianceSession.Id,
                980m,
                "short twenty",
                varianceSession.Version,
                "overdue-variance-owner",
                "owner finalized",
                FinalizeOverdue: true),
            default));
        Assert.True(ownerFinalized.Close!.IsOverdue);
        Assert.Equal(-20m, ownerFinalized.Close.Variance);
    }

    [Fact]
    public async Task PersonalOpenRace_SameUser_CreatesExactlyOneOpenSession()
    {
        await using var db = await fixture.AcquireDatabaseAsync();
        var (shop, _, staff, _) = await SeedAsync(db.MigratorConnectionString);
        await using var setup = new TillTestContext(db.MigratorConnectionString);
        await using var barrier = await TillPostgresBarrier.CreateAsync(db.MigratorConnectionString, "till_sessions", shop);

        async Task<ErrorOr.ErrorOr<TillSessionDto>> OpenAsync(string name)
        {
            await using var worker = new TillTestContext(db.MigratorConnectionString);
            return await worker.Lifecycle.OpenPersonalAsync(
                new OpenPersonalTillCommand(shop, staff, name, 200m, Guid.NewGuid().ToString()),
                default);
        }

        var one = OpenAsync("Race 1");
        var firstPid = await barrier.WaitForArrivalAsync();
        var two = OpenAsync("Race 2");
        await barrier.WaitForBlockedByAsync(firstPid);
        await barrier.ReleaseAsync();

        var results = await Task.WhenAll(one, two).WaitAsync(TimeSpan.FromSeconds(15));
        Assert.Single(results, x => !x.IsError);
        Assert.Equal("Till.CashierAlreadyOpen", Assert.Single(results, x => x.IsError).FirstError.Code);
        Assert.Equal(1, await setup.Db.TillSessions.CountAsync(x => x.ShopId == shop && x.State == TillSessionState.Open));
    }

    [Fact]
    public async Task Api_PostTillsSessions_OpensPersonalSessionUnderRuntimeRole()
    {
        using var factory = new ApiWebApplicationFactory(fixture);
        await factory.InitializeAsync();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var registered = await client.EnrollAsync(
            new
            {
                email = $"personal-till-{Guid.NewGuid():N}@example.test",
                password = "Pass123!Aa",
                firstName = "Personal",
                lastName = "Cashier"
            });
        registered.EnsureSuccessStatusCode();
        var auth = await registered.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.GetProperty("accessToken").GetString());
        var createdShop = await client.PostAsJsonAsync(
            "/api/shops",
            new { name = "Personal Till Shop", address = "Address", city = "City", state = "State", pincode = "560001" });
        createdShop.EnsureSuccessStatusCode();
        var scope = await createdShop.Content.ReadFromJsonAsync<JsonElement>();
        var shopId = scope.GetProperty("activeShopId").GetGuid();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", scope.GetProperty("accessToken").GetString());
        using var enabled = await client.PutAsJsonAsync(
            $"/api/shops/{shopId}/till-settings",
            new { enabled = true, expectedVersion = 0, reason = "Enable personal tills", confirmed = true });
        enabled.EnsureSuccessStatusCode();

        using var opened = await client.PostAsJsonAsync(
            "/api/tills/sessions",
            new { name = "Morning Counter", openingFloat = 500m, operationKey = "personal-open-1" });
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        var session = (await opened.Content.ReadFromJsonAsync<TillSessionDto>(JsonOptions))!;
        Assert.Equal("Morning Counter", session.TillName);
        Assert.Equal(500m, session.OpeningFloat);

        using var duplicate = await client.PostAsJsonAsync(
            "/api/tills/sessions",
            new { name = "Second Counter", openingFloat = 100m, operationKey = "personal-open-2" });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Contains("Till.CashierAlreadyOpen", await duplicate.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }
}
