using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Identity.Client;
using Sankrav.Identity.Contracts;

namespace Sankrav.Retail.Infrastructure.Account;

[Application.Common.Licensing.LicenceAction(Application.Common.Licensing.LicenceAction.InternalService)]
internal sealed partial class AccountWorker(IServiceScopeFactory scopes, ILogger<AccountWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await TickAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                Failed(logger, ex.GetType().Name);
            }
        }
    }

    private async Task TickAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(50));
        await scope.ServiceProvider.GetRequiredService<AccountMaintenance>().RunAsync(timeout.Token);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Retail account maintenance failed with {FailureType}.")]
    private static partial void Failed(ILogger logger, string failureType);
}

internal sealed partial class AccountMaintenance(
    ApplicationDbContext db,
    AccountSettings settings,
    TimeProvider clock,
    IServiceProvider services,
    ILogger<AccountMaintenance> logger,
    AssignedAccount? assigned = null)
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Retail sign-in report delayed with {FailureType}.")]
    private static partial void ReportFailed(ILogger logger, string failureType);

    // Raw SQL reason: Acquire the worker lease by conditional upsert using the database clock across replicas.
    internal async Task RunAsync(CancellationToken ct)
    {
        // Each replica reports its own sign-ins, including replicas without the shared delivery lease.
        if (assigned is not null)
        {
            try
            {
                await assigned.ReportAsync(ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // A Publisher outage must not starve revocations, invitations or deletion reviews.
                ReportFailed(logger, ex.GetType().Name);
            }
        }

        var holder = Guid.NewGuid();
        var acquired = await db.Database.ExecuteSqlAsync($"""
            INSERT INTO account_lease VALUES(1,{holder},now()+interval '60 seconds')
            ON CONFLICT(id) DO UPDATE SET holder=excluded.holder,expires=excluded.expires
              WHERE account_lease.expires<now()
            """, ct);
        if (acquired == 0)
        {
            return;
        }

        try
        {
            await CleanupAsync(ct);
            // Local expiry and retention continue before activation. Durable deliveries wait for credentials.
            if (assigned is not null && assigned.Current is null)
            {
                return;
            }

            var client = services.GetRequiredService<IProductIdentityClient>();
            await TerminateAsync(client, ct);
            await services.GetRequiredService<ProtectionGate>().RunAsync(ct);
            await services.GetRequiredService<InvitationDelivery>().RunAsync(ct);
            await services.GetRequiredService<AccountInbox>().RepairAsync(client, ct);
            await services.GetRequiredService<DeletionReviews>().RunAsync(ct);
        }
        finally
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE account_lease SET expires=now() WHERE holder={holder}", CancellationToken.None);
        }
    }

    // Raw SQL reason: Fetch a bounded ordered batch of due central sign-outs without loading credential rows.
    private async Task TerminateAsync(IProductIdentityClient client, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var batch = await db.Database.SqlQuery<Termination>($"""
            SELECT issuer AS issuer,subject AS subject,sid AS sid,attempts AS attempts
            FROM account_terminations WHERE due<={now} ORDER BY due LIMIT 16
            """).ToListAsync(ct);
        foreach (var row in batch)
        {
            await row.SendAsync(db, client, clock, ct);
        }
    }

    private sealed record Backlog(long Events, long Terminations, long Signals, long Failed);

    // Raw SQL reason: Bound each PostgreSQL retention delete by ctid and read backlog counts in one statement.
    private async Task CleanupAsync(CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var cutoff = now.AddDays(-settings.RetentionDays);
        await db.Database.ExecuteSqlAsync($"""
            DELETE FROM account_attempts WHERE ctid IN (SELECT ctid FROM account_attempts WHERE expires<={now} LIMIT 500);
            DELETE FROM account_app_attempts WHERE ctid IN (SELECT ctid FROM account_app_attempts WHERE expires<={now} LIMIT 500);
            DELETE FROM account_tombstones WHERE ctid IN (SELECT ctid FROM account_tombstones WHERE retain_until<={now} LIMIT 500);
            DELETE FROM account_event_inbox WHERE ctid IN (SELECT ctid FROM account_event_inbox WHERE applied<{cutoff} LIMIT 500);
            DELETE FROM account_logout_inbox WHERE ctid IN (SELECT ctid FROM account_logout_inbox WHERE received<{cutoff} LIMIT 500);
            DELETE FROM account_terminations WHERE ctid IN (SELECT ctid FROM account_terminations WHERE finished_at<{cutoff} LIMIT 500);
            """, ct);
        await PurgeEndedSessionsAsync(cutoff, ct);
        var counts = await db.Database.SqlQuery<Backlog>($"""
            SELECT (SELECT count(*) FROM account_event_inbox WHERE applied IS NULL) AS events,
                   (SELECT count(*) FROM account_terminations WHERE due IS NOT NULL) AS terminations,
                   (SELECT count(*) FROM account_signals WHERE due IS NOT NULL) AS signals,
                   (SELECT count(*) FROM account_signals WHERE failed)
                   + (SELECT count(*) FROM account_terminations WHERE failed) AS failed
            """).SingleAsync(ct);
        Record("failed", counts.Failed);
        Record("events", counts.Events);
        Record("terminations", counts.Terminations);
        Record("signals", counts.Signals);
    }

    /// <summary>
    /// Deletes sessions that expired before the cutoff, with their refresh tokens. Revoking a session stops its expiry
    /// from moving, so expiry covers revoked sessions too. The central session must be over as well, because signing out
    /// everywhere finds it through this row. A session that can still renew keeps every token it ever used, however old,
    /// because presenting a used one again is what reveals a stolen copy.
    /// </summary>
    /// <remarks>
    /// Tokens go first and a session only once it has none, so the foreign key cascade never makes a delete unbounded.
    /// The two statements commit separately and skip locked rows, so neither can deadlock with a sign-out, which locks
    /// sessions before tokens.
    /// </remarks>
    // Raw SQL reason: Bounded deletes that skip locked rows have no EF translation.
    private async Task PurgeEndedSessionsAsync(DateTimeOffset cutoff, CancellationToken ct)
    {
        await db.Database.ExecuteSqlAsync($"""
            DELETE FROM refresh_tokens WHERE id = ANY(ARRAY(
                SELECT t.id FROM refresh_tokens t JOIN auth_sessions s ON s.id=t.auth_session_id
                WHERE s.expires_at<{cutoff} AND s.provider_expires_at<{cutoff}
                LIMIT 500 FOR UPDATE OF t SKIP LOCKED))
            """, ct);
        await db.Database.ExecuteSqlAsync($"""
            DELETE FROM auth_sessions WHERE id = ANY(ARRAY(
                SELECT s.id FROM auth_sessions s
                WHERE s.expires_at<{cutoff} AND s.provider_expires_at<{cutoff}
                    AND NOT EXISTS (SELECT FROM refresh_tokens t WHERE t.auth_session_id=s.id)
                LIMIT 500 FOR UPDATE OF s SKIP LOCKED))
            """, ct);
    }

    private static void Record(string kind, long count) =>
        AccountMetrics.Pending.Record(count, new KeyValuePair<string, object?>("kind", kind));
}

internal sealed record Termination(string Issuer, string Subject, string Sid, int Attempts)
{
    // Account's answer that Retail holds no such central session, so there is nothing left to end.
    private static bool NotBound(IdentityClientException ex) => ex is { StatusCode: 403, Code: "local_access_denied" };

    // Raw SQL reason: Apply retry scheduling and acknowledgement to the same termination in a conditional update.
    internal async Task SendAsync(ApplicationDbContext db, IProductIdentityClient client, TimeProvider clock, CancellationToken ct)
    {
        DateTimeOffset? next = null;
        var failed = false;
        try
        {
            var receipt = await client.TerminateAsync(new Binding(Subject, Sid), ct);
            if (!receipt.Committed || receipt.Id != Sid)
            {
                throw new IdentityClientException("missing_receipt");
            }
        }
        catch (IdentityClientException ex) when (ProviderCall.Permanent(ex) && (NotBound(ex) || !ProviderCall.Refused(ex)))
        {
            failed = true;
        }
        catch (Exception ex) when ((ProviderCall.Transient(ex) || ProviderCall.Refused(ex)) && !ct.IsCancellationRequested)
        {
            next = Retry.Next(clock.GetUtcNow(), Attempts, ex);
        }

        await db.Database.ExecuteSqlAsync($"""
            UPDATE account_terminations SET attempts=attempts+1,due={next},failed={failed},
                finished_at=CASE WHEN {next}::timestamptz IS NULL AND NOT {failed} THEN now() ELSE NULL END
            WHERE issuer={Issuer} AND subject={Subject} AND sid={Sid} AND due IS NOT NULL
            """, ct);
    }
}
