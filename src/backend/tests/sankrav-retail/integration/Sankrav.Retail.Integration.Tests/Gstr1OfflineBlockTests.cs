using System.Net;
using System.Text.Json;

namespace Sankrav.Retail.Integration.Tests;

/// <summary>How a block of 25 offline invoice numbers appears in the documents-issued summary (GSTR-1 Table 13).</summary>
[Collection("Integration Tests")]
public sealed class Gstr1OfflineBlockTests(PostgreSqlTestFixture fixture) : GstReturnTestBase(fixture)
{
    [Fact]
    public async Task BlockInsideOnePeriod_ReportsIssuedAndUnusedNumbers()
    {
        using var shop = await OpenShopAsync();
        var stock = await StockAsync(shop);
        Clock.Set(Utc(2026, 10, 10, 8, 0));
        var numbers = await ReserveLeaseNumbersAsync(shop, 25);
        await SyncIssuedAsync(shop, stock, numbers[0], Utc(2026, 10, 10, 10, 0));
        await SyncIssuedAsync(shop, stock, numbers[1], Utc(2026, 10, 11, 10, 0));
        Clock.Set(Utc(2026, 11, 5, 10, 0));

        var october = await ReadInvoiceSeriesAsync(shop, "2026-10");

        Assert.Equal(new SeriesRow(numbers[0], numbers[24], 25, 23, 2), october);
    }

    [Fact]
    public async Task BlockAcrossTwoPeriods_NeverReportsTheFirstPeriodsInvoicesAsCancelledInTheSecond()
    {
        using var shop = await OpenShopAsync();
        var stock = await StockAsync(shop);
        Clock.Set(Utc(2026, 10, 28, 8, 0));
        var numbers = await ReserveLeaseNumbersAsync(shop, 25);
        await SyncIssuedAsync(shop, stock, numbers[0], Utc(2026, 10, 28, 10, 0));
        await SyncIssuedAsync(shop, stock, numbers[1], Utc(2026, 10, 29, 10, 0));
        await SyncIssuedAsync(shop, stock, numbers[2], Utc(2026, 10, 30, 10, 0));
        await SyncIssuedAsync(shop, stock, numbers[3], Utc(2026, 11, 2, 10, 0));
        await SyncIssuedAsync(shop, stock, numbers[4], Utc(2026, 11, 3, 10, 0));
        Clock.Set(Utc(2026, 12, 5, 10, 0));

        Assert.Equal(new SeriesRow(numbers[0], numbers[2], 3, 0, 3), await ReadInvoiceSeriesAsync(shop, "2026-10"));
        Assert.Equal(new SeriesRow(numbers[3], numbers[24], 22, 20, 2), await ReadInvoiceSeriesAsync(shop, "2026-11"));
    }

    [Fact]
    public async Task ActiveBlock_IsLeftOutUntilItExpires()
    {
        using var shop = await OpenShopAsync();
        Clock.Set(Utc(2026, 10, 10, 8, 0));
        var numbers = await ReserveLeaseNumbersAsync(shop, 25);

        Clock.Set(Utc(2026, 10, 12, 8, 0));
        Assert.Null(await ReadInvoiceSeriesAsync(shop, "2026-10"));

        Clock.Set(Utc(2026, 10, 19, 8, 0));
        Assert.Equal(new SeriesRow(numbers[0], numbers[24], 25, 25, 0), await ReadInvoiceSeriesAsync(shop, "2026-10"));
    }

    [Fact]
    public async Task InvoiceTheServerHoldsButCouldNotPost_IsAGapAndNotACancellation()
    {
        using var shop = await OpenShopAsync();
        var stock = await StockAsync(shop);
        Clock.Set(Utc(2026, 10, 10, 8, 0));
        var numbers = await ReserveLeaseNumbersAsync(shop, 25);
        await SyncIssuedAsync(shop, stock, numbers[0], Utc(2026, 10, 10, 10, 0));
        var unknownBatch = stock with { BatchId = Guid.NewGuid() };
        var refused = await OfflineSyncAsync(
            shop, GstOfflinePayload("offline-refused", numbers[1], unknownBatch, Utc(2026, 10, 10, 10, 0), shop.UserId));
        Assert.Equal(JsonValueKind.Null, refused.GetProperty("saleId").ValueKind);
        Clock.Set(Utc(2026, 11, 5, 10, 0));

        var summary = await ReadSummaryAsync(shop, "2026-10");

        Assert.Equal(new SeriesRow(numbers[0], numbers[24], 24, 23, 1), InvoiceSeries(summary));
        Assert.Contains(
            summary.GetProperty("checklist").EnumerateArray(),
            item => item.GetProperty("code").GetString() == "NumberingGaps");
    }

    private async Task SyncIssuedAsync(Shop shop, Stock stock, string number, DateTimeOffset soldAt)
    {
        Clock.Set(soldAt.AddMinutes(5));
        AssertOfflineSynced(await OfflineSyncAsync(shop, GstOfflinePayload($"offline-{number}", number, stock, soldAt, shop.UserId)));
    }

    private static async Task<SeriesRow?> ReadInvoiceSeriesAsync(Shop shop, string period) =>
        InvoiceSeries(await ReadSummaryAsync(shop, period));

    private static async Task<JsonElement> ReadSummaryAsync(Shop shop, string period)
    {
        using var response = await SendAsync(shop, HttpMethod.Get, $"/api/gst-returns/gstr1/{period}/gstr1");
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, body);
        return JsonElement.Parse(body);
    }

    private static SeriesRow? InvoiceSeries(JsonElement summary) =>
        summary.GetProperty("sections").GetProperty("docs").EnumerateArray()
            .Where(row => row.GetProperty("documentType").GetString() == "Invoices for outward supply")
            .Select(row => new SeriesRow(
                row.GetProperty("from").GetString()!,
                row.GetProperty("to").GetString()!,
                row.GetProperty("totalCount").GetInt32(),
                row.GetProperty("cancelledCount").GetInt32(),
                row.GetProperty("netIssuedCount").GetInt32()))
            .SingleOrDefault();

    private sealed record SeriesRow(string From, string To, int Total, int Cancelled, int NetIssued);
}
