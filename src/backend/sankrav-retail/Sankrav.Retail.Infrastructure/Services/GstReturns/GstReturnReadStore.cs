using Sankrav.Retail.Shared.Web.Persistence;
using System.Data;
using System.Globalization;
using Sankrav.Retail.Application.Features.Exports.Sales.Services;
using Sankrav.Retail.Application.Features.GstReturns.Gstr1.Services;
using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Sankrav.Retail.Infrastructure.Services.GstReturns;

/// <summary>
/// Read-only repeatable-read snapshot store for GSTR-1 / IFF report generation, with a passthrough mode
/// (<see cref="UseCurrentTransaction"/>) for computing figures inside an existing prepare/file transaction.
/// </summary>
public sealed class GstReturnReadStore(ApplicationDbContext context) : IGstReturnReadStore
{

    public async Task<IGstReturnReadSnapshot> OpenSnapshotAsync(CancellationToken cancellationToken)
    {
        if (context.Database.CurrentTransaction is not null
                || System.Transactions.Transaction.Current is not null)
        {
            throw new InvalidOperationException("GSTR-1 exports require their own read-only repeatable-read transaction.");
        }

        var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        try
        {
            await context.SetReadOnlyAsync(cancellationToken);
            return new GstReturnReadSnapshot(context, transaction);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public IGstReturnReadSnapshot UseCurrentTransaction() =>
        new GstReturnReadSnapshot(context, ownedTransaction: null);
}

internal sealed partial class GstReturnReadSnapshot(
    ApplicationDbContext db,
    IDbContextTransaction? ownedTransaction) : IGstReturnReadSnapshot
{
    private const int IssuedNumberLookupSize = 5_000;

    public ValueTask DisposeAsync() =>
        ownedTransaction is not null ? ownedTransaction.DisposeAsync() : ValueTask.CompletedTask;

    public async Task<long> CountOutwardRowsAsync(
        Guid shopId,
        IReadOnlyList<int> returnPeriods,
        CancellationToken cancellationToken)
    {
        var periods = returnPeriods.ToArray();
        return await db.GstOutwardLines
            .AsNoTracking()
            .Where(l => l.ShopId == shopId && periods.Contains(l.ReturnPeriod))
            .LongCountAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Gstr1OutwardRow>> ReadOutwardRowsPageAsync(
        Guid shopId,
        IReadOnlyList<int> returnPeriods,
        Gstr1OutwardCursor? cursor,
        int pageSize,
        CancellationToken cancellationToken)
    {
        if (pageSize is < 1 or > ExportReadLimits.PageSize)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize));
        }

        var periods = returnPeriods.ToArray();
        var query = db.GstOutwardLines
            .AsNoTracking()
            .Where(l => l.ShopId == shopId && periods.Contains(l.ReturnPeriod));

        if (cursor is not null)
        {
            var lastPeriod = cursor.ReturnPeriod;
            var lastId = cursor.LastId;
            query = query.Where(l =>
                l.ReturnPeriod > lastPeriod
                || (l.ReturnPeriod == lastPeriod && l.Id.CompareTo(lastId) > 0));
        }

        return await query
            .OrderBy(l => l.ReturnPeriod)
            .ThenBy(l => l.Id)
            .Take(pageSize)
            .Select(l => new Gstr1OutwardRow(
                l.Id,
                l.Gstin,
                l.DocKind,
                l.EntryKind,
                l.ReversesLineId,
                l.DocType,
                l.DocSeries,
                l.DocNumber,
                l.DocDate,
                l.ReturnPeriod,
                l.FiscalYearStart,
                l.SaleId,
                l.SaleReturnId,
                l.OriginalDocNumber,
                l.OriginalDocDate,
                l.BuyerGstin,
                l.BuyerStateCode,
                l.BuyerRegType,
                l.PlaceOfSupply,
                l.IsInterstate,
                l.ReverseCharge,
                l.LineNumber,
                l.SupplyClass,
                l.NeedsClassReview,
                l.HsnSac,
                l.Uqc,
                l.Quantity,
                l.RatePercent,
                l.TaxableValue,
                l.Igst,
                l.Cgst,
                l.SgstUtgst,
                l.Cess,
                l.IsUnionTerritoryTax,
                l.InvoiceValue))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Gstr1ExpiredLeaseFact>> ReadExpiredLeasesAsync(
        Guid shopId,
        DateOnly periodStart,
        DateOnly periodEnd,
        CancellationToken cancellationToken)
    {
        // Return periods are business (IST) months: a lease expiring at 01:30 IST on the 1st belongs to that month,
        // although it is still the previous day in UTC.
        var start = BusinessCalendar.StartOf(periodStart);
        var endExclusive = BusinessCalendar.StartOf(periodEnd.AddDays(1));
        var leases = new List<ExpiredLeaseRow>();
        var issuedNumbers = new HashSet<string>(StringComparer.Ordinal);
        Guid? after = null;
        while (true)
        {
            var page = await ReadExpiredLeasePageAsync(shopId, start, endExclusive, after, cancellationToken);
            leases.AddRange(page);
            await AddIssuedNumbersAsync(shopId, page, issuedNumbers, cancellationToken);
            if (page.Count < ExportReadLimits.PageSize)
            {
                break;
            }

            after = page[^1].Id;
        }

        return leases
            .OrderBy(l => l.FiscalYearStart)
            .ThenBy(l => l.Prefix, StringComparer.Ordinal)
            .ThenBy(l => l.RangeStart)
            .Select(lease => ToFact(lease, issuedNumbers))
            .ToArray();
    }

    // Read across every period: a number used in an earlier month belongs to that month's Table 13. An invoice the
    // server holds but has not posted was still handed to a customer, so its number counts as used too.
    private async Task AddIssuedNumbersAsync(
        Guid shopId,
        List<ExpiredLeaseRow> leases,
        HashSet<string> issuedNumbers,
        CancellationToken cancellationToken)
    {
        var leasedNumbers = leases
            .SelectMany(lease => Enumerable.Range(lease.RangeStart, lease.RangeEnd - lease.RangeStart + 1).Select(lease.FormatNumber));
        foreach (var numbers in leasedNumbers.Chunk(IssuedNumberLookupSize))
        {
            var posted = db.Sales
                .AsNoTracking()
                .Where(s => s.ShopId == shopId && numbers.Contains(s.InvoiceNumber))
                .Select(s => s.InvoiceNumber);
            var submitted = db.OfflineSubmissions
                .AsNoTracking()
                .Where(s => s.ShopId == shopId && numbers.Contains(s.InvoiceNumber))
                .Select(s => s.InvoiceNumber);
            issuedNumbers.UnionWith(await posted.Union(submitted).ToListAsync(cancellationToken));
        }
    }

    private async Task<List<ExpiredLeaseRow>> ReadExpiredLeasePageAsync(
        Guid shopId,
        DateTimeOffset start,
        DateTimeOffset endExclusive,
        Guid? after,
        CancellationToken cancellationToken)
    {
        var query = db.InvoiceLeases
            .AsNoTracking()
            .Where(l => l.ShopId == shopId
                && l.ExpiresAt >= start
                && l.ExpiresAt < endExclusive);
        if (after is { } lastId)
        {
            query = query.Where(l => l.Id.CompareTo(lastId) > 0);
        }

        return await query
            .OrderBy(l => l.Id)
            .Take(ExportReadLimits.PageSize)
            .Select(l => new ExpiredLeaseRow(
                l.Id,
                l.InvoiceSequence.SeriesCode,
                l.Prefix,
                l.FiscalYearStart,
                l.NumberPadding,
                l.RangeStart,
                l.RangeEnd))
            .ToListAsync(cancellationToken);
    }

    // A device issues its numbers in order, so everything up to the last issued number was used. A missing number
    // before it may be an invoice the device has not synced yet, so it is left to the numbering-gap warning.
    private static Gstr1ExpiredLeaseFact ToFact(ExpiredLeaseRow lease, HashSet<string> issuedNumbers)
    {
        var lastIssued = lease.RangeEnd;
        while (lastIssued >= lease.RangeStart && !issuedNumbers.Contains(lease.FormatNumber(lastIssued)))
        {
            lastIssued--;
        }

        return new Gstr1ExpiredLeaseFact(
            lease.Series,
            lease.Prefix,
            lease.FiscalYearStart,
            lease.NumberPadding,
            lease.RangeStart,
            lease.RangeEnd,
            lastIssued - lease.RangeStart + 1);
    }

    private sealed record ExpiredLeaseRow(
        Guid Id,
        string Series,
        string Prefix,
        int FiscalYearStart,
        int NumberPadding,
        int RangeStart,
        int RangeEnd)
    {
        public string FormatNumber(int counter) =>
            Prefix + counter.ToString($"D{NumberPadding}", CultureInfo.InvariantCulture);
    }
}
