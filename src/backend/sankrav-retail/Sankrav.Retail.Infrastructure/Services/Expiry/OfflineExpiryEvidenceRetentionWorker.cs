using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Features.Expiry;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Sankrav.Retail.Infrastructure.Services.Expiry;

/// <summary>
/// Runs the daily evidence cleanup. Every replica may run it: the deletes are idempotent and each shop's batch is
/// serialized by the shop's expiry fence.
/// </summary>
[LicenceAction(LicenceAction.InternalService)]
internal sealed partial class OfflineExpiryEvidenceRetentionWorker(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<OfflineExpiryEvidenceRetentionWorker> logger) : BackgroundService
{
    // The first pass comes soon after a start, so frequent deployments cannot postpone the cleanup for ever.
    private static readonly TimeSpan FirstPassDelay = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan PassInterval = TimeSpan.FromDays(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(FirstPassDelay, clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            timer.Period = PassInterval;
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var retention = scope.ServiceProvider.GetRequiredService<OfflineExpiryEvidenceRetention>();
                await retention.PurgeExpiredAsync(clock.GetUtcNow(), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
#pragma warning disable CA1031 // A failed pass must not stop subsequent work.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                LogCleanupFailure(logger, exception.GetType().Name);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Offline expiry evidence retention sweep failed ({Cause}).")]
    private static partial void LogCleanupFailure(ILogger logger, string cause);
}

/// <summary>
/// Deletes offline expiry evidence once it is old enough that no device can still issue against it, except the rows an
/// unfinished offline invoice still needs to be posted or reviewed.
/// </summary>
public sealed class OfflineExpiryEvidenceRetention(
    ApplicationDbContext db,
    ITenantWriteScope tenantScope,
    IExpiryPolicyFence expiryFence)
{
    /// <summary>One day longer than the seven days for which evidence can support an offline sale.</summary>
    public static readonly TimeSpan RetentionPeriod = TimeSpan.FromDays(8);

    internal const int DeleteBatchSize = 500;
    private const int ShopPageSize = 100;

    public async Task PurgeExpiredAsync(DateTimeOffset now, CancellationToken ct)
    {
        var cutoff = now - RetentionPeriod;
        Guid? cursor = null;
        while (true)
        {
            var shops = await ReadShopPageAsync(cursor, ct);
            foreach (var shopId in shops)
            {
                await PurgeShopAsync(shopId, cutoff, ct);
            }

            if (shops.Count < ShopPageSize)
            {
                return;
            }

            cursor = shops[^1];
        }
    }

    private async Task PurgeShopAsync(Guid shopId, DateTimeOffset cutoff, CancellationToken ct)
    {
        int deleted;
        do
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            // The internal retention sweep visits registered shops one at a time without bypassing tenant policies.
            await tenantScope.EnterAsync(shopId, ct);
            // Offline sync validates evidence and opens its case under the shared fence, so holding it exclusively
            // means every case that relied on a row is already visible to the delete below.
            var fence = await expiryFence.AcquireAsync(shopId, exclusive: true, ct);
            if (fence.IsError)
            {
                // A busy shop is left for the next pass.
                return;
            }

            deleted = await DeleteUnneededBatchAsync(shopId, cutoff, ct);
            await transaction.CommitAsync(ct);
        }
        while (deleted == DeleteBatchSize);
    }

    // An invoice still needs its evidence while it has an unresolved case, or was received but neither posted nor given a case.
    // Raw SQL reason: The evidence ids live inside the frozen jsonb payload, and a bounded DELETE has no EF translation.
    private Task<int> DeleteUnneededBatchAsync(Guid shopId, DateTimeOffset cutoff, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync(
            $"""
            WITH needed AS MATERIALIZED (
                SELECT lower(trim(BOTH '"' FROM evidence.id::text)) AS id
                FROM offline_submissions s
                CROSS JOIN LATERAL jsonb_path_query(s.payload_json, '$.items[*].expiryEvidence.evidenceId') AS evidence(id)
                WHERE s.shop_id = {shopId}
                    AND (EXISTS (SELECT FROM reconciliation_issues i
                            WHERE i.offline_submission_id = s.id AND i.status <> {(int)ReconciliationCaseStatus.Resolved})
                        OR (s.sale_id IS NULL
                            AND NOT EXISTS (SELECT FROM reconciliation_issues i WHERE i.offline_submission_id = s.id)))
            )
            DELETE FROM offline_expiry_evidence WHERE id IN (
                SELECT e.id FROM offline_expiry_evidence e
                WHERE e.shop_id = {shopId} AND e.captured_at <= {cutoff}
                    AND NOT EXISTS (SELECT FROM needed n WHERE n.id = e.id::text)
                ORDER BY e.captured_at
                LIMIT {DeleteBatchSize})
            """,
            ct);

    private Task<List<Guid>> ReadShopPageAsync(Guid? cursor, CancellationToken ct)
    {
        var shops = db.Shops.AsNoTracking();
        if (cursor is { } last)
        {
            shops = shops.Where(shop => shop.Id.CompareTo(last) > 0);
        }

        return shops.OrderBy(shop => shop.Id).Take(ShopPageSize).Select(shop => shop.Id).ToListAsync(ct);
    }
}
