using System.Net;
using Sankrav.Retail.Infrastructure.Account;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Sankrav.Retail.Integration.Tests;

public sealed partial class RefreshRotationConcurrencyTests
{
    // ── Retention ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Only a session whose local and central windows both closed longer ago than the retention period goes, and its
    /// credentials go with it. When it was revoked does not matter: a revoked session still has to outlive its expiry.
    /// </summary>
    [Fact]
    public async Task Cleanup_DeletesOnlySessionsThatEndedBeforeTheRetentionPeriod()
    {
        using var client = Client();
        var retention = RetentionPeriod();
        var now = DateTimeOffset.UtcNow;
        var past = now - retention - TimeSpan.FromDays(1);
        var recent = now - retention + TimeSpan.FromDays(1);

        var ended = await EnrollAsync(client, Email());
        await RenewAsync(client, ended.RefreshToken);
        await EndWindowsAsync(ended.SessionId, local: past, central: past);
        var endedRecently = await EnrollAsync(client, Email());
        await EndWindowsAsync(endedRecently.SessionId, local: recent, central: past);
        var centrallyOpen = await EnrollAsync(client, Email());
        await EndWindowsAsync(centrallyOpen.SessionId, local: past, central: recent);
        var revokedLongAgo = await EnrollAsync(client, Email());
        await EndWindowsAsync(revokedLongAgo.SessionId, local: recent, central: past, revoked: past.AddDays(-30));
        var live = await EnrollAsync(client, Email());

        await RunMaintenanceAsync();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Guid[] kept = [endedRecently.SessionId, centrallyOpen.SessionId, revokedLongAgo.SessionId, live.SessionId];
        Assert.Equal(kept.Order(), (await db.AuthSessions.Select(x => x.Id).ToListAsync()).Order());
        Assert.Equal(kept.Order(), (await db.RefreshTokens.Select(x => x.AuthSessionId).ToListAsync()).Order());
        Assert.True(await db.Users.AnyAsync(x => x.Id == ended.UserId));
        Assert.Equal(HttpStatusCode.OK, await GetShopsAsync(client, live.AccessToken));
    }

    /// <summary>
    /// A device in daily use keeps one session for as long as it is used. A credential it exchanged long ago must stay
    /// recognisable, or a stolen copy of it would be refused without ending the session it was stolen from.
    /// </summary>
    [Fact]
    public async Task Cleanup_KeepsReplayDetectionForEveryCredentialOfALiveSession()
    {
        using var client = Client();
        var first = await EnrollAsync(client, Email());
        var latest = await RenewAsync(client, first.RefreshToken);
        var longAgo = DateTimeOffset.UtcNow - RetentionPeriod() - TimeSpan.FromDays(100);
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.RefreshTokens
                .Where(x => x.AuthSessionId == first.SessionId && x.ConsumedAt != null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ConsumedAt, longAgo).SetProperty(x => x.ExpiresAt, longAgo));
        }

        await RunMaintenanceAsync();

        Assert.Equal(HttpStatusCode.OK, await GetShopsAsync(client, latest.AccessToken));
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, first.RefreshToken)).StatusCode);
        await AssertNothingSurvivesAsync(first.UserId, client, latest);
    }

    /// <summary>A long rotation chain takes several bounded passes; its session goes only after the last credential.</summary>
    [Fact]
    public async Task Cleanup_FinishesALongRotationChainOverSeveralPasses()
    {
        using var client = Client();
        var ended = await EnrollAsync(client, Email());
        var past = DateTimeOffset.UtcNow - RetentionPeriod() - TimeSpan.FromDays(1);
        await EndWindowsAsync(ended.SessionId, local: past, central: past);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO refresh_tokens
            SELECT (json_populate_record(t, json_build_object('id', gen_random_uuid(), 'token_hash', 'chain-' || n))).*
            FROM refresh_tokens t CROSS JOIN generate_series(1, 600) n WHERE t.auth_session_id = {ended.SessionId}
            """);

        await RunMaintenanceAsync();
        await RunMaintenanceAsync();

        Assert.False(await db.RefreshTokens.AnyAsync(x => x.AuthSessionId == ended.SessionId));
        Assert.False(await db.AuthSessions.AnyAsync(x => x.Id == ended.SessionId));
    }

    private TimeSpan RetentionPeriod() =>
        TimeSpan.FromDays(_factory.Services.GetRequiredService<AccountSettings>().RetentionDays);

    private async Task EndWindowsAsync(
        Guid sessionId,
        DateTimeOffset local,
        DateTimeOffset central,
        DateTimeOffset? revoked = null)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.AuthSessions
            .Where(x => x.Id == sessionId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.ExpiresAt, local)
                .SetProperty(x => x.ProviderExpiresAt, central)
                .SetProperty(x => x.RevokedAt, revoked));
    }

    private async Task RunMaintenanceAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AccountMaintenance>().RunAsync(default);
    }
}
