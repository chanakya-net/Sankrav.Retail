using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Integration.Tests;

internal sealed record CoverageBinding(Guid ShopId, Guid AccountId, Guid AffiliationRequestId);

/// <summary>Coverage cutoffs as the signed receivers record them. They need a migrator connection.</summary>
internal static class CoverageCutoffSeeds
{
    private static readonly string ZeroDigest = new('0', 64);

    /// <summary>Records a consumed coverage exception that ends <paramref name="termId"/> for the outgoing shop.</summary>
    public static async Task SeedExceptionAsync(
        ApplicationDbContext db,
        CoverageBinding binding,
        Guid termId,
        DateTimeOffset cutoffAt,
        DateTimeOffset now)
    {
        var incoming = Shop.Create("Incoming shop", "42 MG Road", "Bengaluru", "Karnataka", "560001", null, null, null);
        db.Add(incoming);
        await db.SaveChangesAsync(CancellationToken.None);
        var exception = Guid.NewGuid();
        var decision = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO public.merchant_coverage_exception_decisions (event_id, exception_id, approval_id, generation, phase,
                account_id, term_id, outgoing_shop_id, outgoing_affiliation_id, incoming_shop_id, incoming_affiliation_id,
                requested_early_start_at, paid_cutover_at, normal_renewal_at, overlap_disposition, member_allowance,
                expires_at, digest, permit_count, permit_digest, fence_hash, outcome, command, assertion, public_key,
                recorded_at)
            VALUES ({decision}, {exception}, {Guid.NewGuid()}, 1, 'CoverageExceptionConsume', {binding.AccountId},
                {termId}, {binding.ShopId}, {binding.AffiliationRequestId}, {incoming.Id}, {Guid.NewGuid()}, {now}, {cutoffAt},
                {cutoffAt.AddDays(1)}, 'CourtesyBridge', 3, {cutoffAt}, {ZeroDigest}, 0, {ZeroDigest}, {ZeroDigest},
                'Consumed', {new byte[] { 1 }}, 'fixture-assertion', 'fixture-key', {now})
            """, CancellationToken.None);
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO public.merchant_coverage_exception_cutoffs (exception_id, generation, account_id, term_id, shop_id,
                affiliation_request_id, cutoff_at, decision_event_id, recorded_at)
            VALUES ({exception}, 1, {binding.AccountId}, {termId}, {binding.ShopId}, {binding.AffiliationRequestId}, {cutoffAt},
                {decision}, {now})
            """, CancellationToken.None);
    }

    /// <summary>Records a prepared transfer that ends the shop's coverage under its current affiliation.</summary>
    public static async Task SeedPreparedTransferAsync(
        ApplicationDbContext db,
        CoverageBinding binding,
        DateTimeOffset cutoverAt,
        DateTimeOffset now)
    {
        var transfer = Guid.NewGuid();
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO public.merchant_transfer_decisions (event_id, transfer_id, shop_id, source_account_id,
                destination_account_id, affiliation_id, cutover_at, paid_through_at, phase, outcome, digest, command,
                recorded_at)
            VALUES ({transfer}, {transfer}, {binding.ShopId}, {binding.AccountId}, {Guid.NewGuid()}, {binding.AffiliationRequestId},
                {cutoverAt}, {cutoverAt.AddDays(1)}, 'TransferPrepare', 'Prepared', {ZeroDigest}, {new byte[] { 1 }},
                {now})
            """, CancellationToken.None);
    }
}
