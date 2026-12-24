using Sankrav.Retail.Application.Features.Sales.Commands.SyncOfflineSales;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Retail.Infrastructure.Services.Expiry;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Integration.Tests;

public sealed partial class ExpiryOfflineTests
{
    private static readonly DateTimeOffset RetentionEnd = Captured + OfflineExpiryEvidenceRetention.RetentionPeriod;

    private static OfflineExpiryEvidenceRetention Retention(ApplicationDbContext db) =>
        new(db, new TenantWriteScope(db), new ExpiryPolicyFence(db));

    [Fact]
    public async Task EvidenceRetention_DeletesEveryShopsRowsOnlyOnceTheyAreEightDaysOld()
    {
        var first = await Seed();
        var second = await Seed();
        var newer = await CaptureAgainAsync(first, Captured.AddSeconds(1), copies: 1);
        await using var db = Db(runtime: true);
        await db.Database.OpenConnectionAsync();

        await Retention(db).PurgeExpiredAsync(RetentionEnd.AddMilliseconds(-1), default);
        Assert.Equal(3, await EvidenceCountAsync(first.Shop, second.Shop));

        await Retention(db).PurgeExpiredAsync(RetentionEnd, default);

        await using var check = Db();
        Assert.Equal(newer, await check.OfflineExpiryEvidence.Select(x => x.Id).ToListAsync());
        var leftOnConnection = await db.Database
            .SqlQuery<string>($"SELECT coalesce(current_setting('app.active_shop_id', true), '') AS \"Value\"")
            .SingleAsync();
        Assert.Equal(string.Empty, leftOnConnection);
    }

    [Fact]
    public async Task EvidenceRetention_KeepsDeletingUntilNoExpiredRowIsLeft()
    {
        var seed = await Seed();
        await CaptureAgainAsync(seed, Captured, copies: OfflineExpiryEvidenceRetention.DeleteBatchSize);
        await using var db = Db(runtime: true);

        await Retention(db).PurgeExpiredAsync(RetentionEnd, default);

        Assert.Equal(0, await EvidenceCountAsync(seed.Shop));
    }

    [Fact]
    public async Task EvidenceRetention_KeepsWhatAnUnresolvedCaseNamesUntilTheCaseIsResolved()
    {
        var seed = await Seed();
        await CaptureAgainAsync(seed, Captured, copies: 1);
        await using var db = Db();
        var submission = await HoldSubmissionAsync(db, seed);
        var issue = OpenCase(seed, submission);
        db.Add(issue);
        await db.SaveChangesAsync();
        await using var runtime = Db(runtime: true);

        await Retention(runtime).PurgeExpiredAsync(RetentionEnd, default);
        Assert.Equal([seed.Evidence], await EvidenceIdsAsync(seed.Shop));

        Assert.False(issue.Escalate(seed.Owner, RetentionEnd).IsError);
        await db.SaveChangesAsync();
        await Retention(runtime).PurgeExpiredAsync(RetentionEnd.AddDays(30), default);
        Assert.Equal([seed.Evidence], await EvidenceIdsAsync(seed.Shop));

        issue.Resolve(seed.Owner, RetentionEnd.AddDays(31));
        await db.SaveChangesAsync();
        await Retention(runtime).PurgeExpiredAsync(RetentionEnd.AddDays(31), default);
        Assert.Empty(await EvidenceIdsAsync(seed.Shop));
    }

    [Fact]
    public async Task EvidenceRetention_KeepsWhatAReceivedButUnprocessedInvoiceNames()
    {
        var seed = await Seed();
        await using var db = Db();
        await HoldSubmissionAsync(db, seed);
        await using var runtime = Db(runtime: true);

        await Retention(runtime).PurgeExpiredAsync(RetentionEnd, default);

        Assert.Equal([seed.Evidence], await EvidenceIdsAsync(seed.Shop));
    }

    [Fact]
    public async Task EvidenceRetention_WaitsForASyncInProgressAndKeepsTheEvidenceOfTheCaseItOpens()
    {
        var seed = await Seed();
        await using var sync = Db();
        await using var transaction = await sync.Database.BeginTransactionAsync();
        Assert.False((await new ExpiryPolicyFence(sync).AcquireAsync(seed.Shop, exclusive: false, default)).IsError);
        await using var runtime = Db(runtime: true);

        var purge = Retention(runtime).PurgeExpiredAsync(RetentionEnd, default);
        await WaitUntilBlockedAsync(sync);
        sync.Add(OpenCase(seed, await HoldSubmissionAsync(sync, seed)));
        await sync.SaveChangesAsync();
        await transaction.CommitAsync();
        await purge;

        Assert.Equal([seed.Evidence], await EvidenceIdsAsync(seed.Shop));
    }

    private async Task<List<Guid>> CaptureAgainAsync(
        (Guid Shop, Guid Owner, Guid Batch, Guid Evidence) seed,
        DateTimeOffset capturedAt,
        int copies)
    {
        await using var db = Db();
        var batch = await db.InventoryBatches.Include(x => x.Item).SingleAsync(x => x.Id == seed.Batch);
        var original = await db.OfflineExpiryEvidence.AsNoTracking().SingleAsync(x => x.Id == seed.Evidence);
        var captured = Enumerable.Range(0, copies)
            .Select(_ => OfflineExpiryEvidence.Capture(Guid.NewGuid(), batch, original.EffectivePolicy, 2, capturedAt))
            .ToList();
        db.AddRange(captured);
        await db.SaveChangesAsync();
        return captured.ConvertAll(x => x.Id);
    }

    private static async Task<OfflineSubmission> HoldSubmissionAsync(
        ApplicationDbContext db,
        (Guid Shop, Guid Owner, Guid Batch, Guid Evidence) seed)
    {
        var request = (await Request(db, seed)).Request;
        var submission = OfflineSubmission.Record(
            seed.Shop,
            request.DeviceId,
            request.ClientSaleId,
            request.Sale.InvoiceNumber,
            OfflineSaleSyncIdempotencyHasher.ComputeHash(seed.Shop, request.DeviceId, request.Sale),
            OfflineSubmissionPayload.Serialize(request.Sale),
            Issued,
            request.Now,
            OfflineSubmissionSource.Sync,
            seed.Owner,
            seed.Owner,
            seed.Owner,
            null,
            null);
        db.Add(submission);
        await db.SaveChangesAsync();
        return submission;
    }

    private static ReconciliationIssue OpenCase(
        (Guid Shop, Guid Owner, Guid Batch, Guid Evidence) seed,
        OfflineSubmission submission) =>
        ReconciliationIssue.Create(
            seed.Shop,
            null,
            submission.ClientSaleId,
            submission.DeviceId,
            ReconciliationIssueType.TillReview,
            "Till.ReviewRequired",
            "held for review",
            seed.Owner,
            invoiceNumber: submission.InvoiceNumber,
            offlineSubmissionId: submission.Id);

    private async Task<int> EvidenceCountAsync(params Guid[] shops)
    {
        await using var db = Db();
        return await db.OfflineExpiryEvidence.CountAsync(x => shops.Contains(x.ShopId));
    }

    private async Task<List<Guid>> EvidenceIdsAsync(Guid shop)
    {
        await using var db = Db();
        return await db.OfflineExpiryEvidence.Where(x => x.ShopId == shop).Select(x => x.Id).ToListAsync();
    }

    /// <summary>Waits until another backend is blocked by the transaction <paramref name="holder"/> has open.</summary>
    private async Task WaitUntilBlockedAsync(ApplicationDbContext holder)
    {
        var holderPid = await holder.Database.SqlQuery<int>($"SELECT pg_backend_pid() AS \"Value\"").SingleAsync();
        await using var observer = Db();
        var deadline = DateTime.UtcNow.AddSeconds(4);
        while (DateTime.UtcNow < deadline)
        {
            var blocked = await observer.Database
                .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE {holderPid} = ANY(pg_blocking_pids(pid))")
                .SingleAsync();
            if (blocked > 0)
            {
                return;
            }

            await Task.Delay(20);
        }

        throw new TimeoutException("The cleanup never waited for the sync in progress.");
    }
}
