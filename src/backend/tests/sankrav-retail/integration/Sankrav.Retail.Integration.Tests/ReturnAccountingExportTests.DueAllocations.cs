using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Integration.Tests;

public sealed partial class ReturnAccountingExportTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(20)]
    public async Task ReturnOnPaidSale_ReferencesEachCreditedBillAndReversesItExactly(int firstDue)
    {
        using var shop = await OpenShopAsync();
        var customer = await AddCustomerAsync(shop);
        var paid = await SellGoodsAsync(shop, customer);
        var first = firstDue == 0 ? null : await SellGoodsAsync(shop, customer, paid: 118m - firstDue);
        var target = await SellGoodsAsync(shop, customer, paid: 0m);
        var id = await RecordReturnAsync(shop, paid, ReturnPayoutDestination.Refund, Line(paid.LineId), 50m);
        var returned = await LoadReturnAsync(id);
        await AssertIncomingCreditAsync(shop, target, returned.ReturnNumber);

        // This bill must be resolved even if it was issued before the voucher export period.
        await ExecuteAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE sales SET business_date = {Today.AddDays(-1)} WHERE id = {target.SaleId}"));
        var opening = await OpeningBillsAsync(shop, Today);
        var openBill = Assert.Single(opening);
        Assert.Equal(target.InvoiceNumber, openBill.Key);
        Assert.Equal(-(68m + firstDue), openBill.Value);

        using var voided = await SendAsync(shop, HttpMethod.Post, $"/api/sales/returns/{id}/void", new { reason = "Entered in error" });
        Assert.Equal(HttpStatusCode.NoContent, voided.StatusCode);
        await AssertIncomingCreditAsync(shop, target, null);
        var restored = await OpeningBillsAsync(shop, Today);
        Assert.Equal(-118m, restored[target.InvoiceNumber]);
        Assert.DoesNotContain(paid.InvoiceNumber, restored.Keys);

        var expected = new Dictionary<string, decimal> { [target.InvoiceNumber] = 50m - firstDue };
        if (first is not null)
        {
            Assert.Equal(-firstDue, restored[first.InvoiceNumber]);
            expected.Add(first.InvoiceNumber, firstDue);
        }

        using var response = await SendAsync(shop, HttpMethod.Get,
            $"/api/exports/tally?scope=All&from={Today:yyyy-MM-dd}&to={Today:yyyy-MM-dd}");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        Assert.True(response.IsSuccessStatusCode, Encoding.UTF8.GetString(bytes));
        var xml = TallyImportXml.ReadVouchers(bytes);
        var credit = TallyImportXml.SingleVoucher(xml, "Credit Note");
        Assert.Equal(paid.InvoiceNumber, (string?)credit.Element("REFERENCE"));
        AssertCreditedBills(credit, expected, 1m);
        AssertCreditedBills(TallyImportXml.SingleVoucher(xml, "Journal"), expected, -1m);
        await VerifyEarlierOpeningAsync(shop, customer, id, opening);
    }

    private async Task VerifyEarlierOpeningAsync(Shop shop, Guid customerId, Guid id, Dictionary<string, decimal> expected)
    {
        // Separate the fixture's return and void into different days, then export the earlier cutoff again.
        var day = Today.AddDays(-1);
        await ExecuteAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE sales SET business_date = {day} WHERE customer_id = {customerId}"));
        await ExecuteAsync(db => db.Database.ExecuteSqlAsync(
            $"UPDATE sale_returns SET business_date = {day} WHERE id = {id}"));
        await ExecuteAsync(db => db.Database.ExecuteSqlAsync(
            $"""
            UPDATE customer_ledger_entries SET entry_date = {day}
            WHERE customer_id = {customerId} AND entry_type <> 'RETURN_CREDIT_REVERSAL'
            """));
        Assert.Equal(expected, await OpeningBillsAsync(shop, day));
    }

    [Fact]
    public async Task ZeroOverrideOnPaidInvoice_WithOtherDues_PostsWithoutAReason()
    {
        using var shop = await OpenShopAsync();
        var customer = await AddCustomerAsync(shop);
        var paid = await SellGoodsAsync(shop, customer);
        await SellGoodsAsync(shop, customer, paid: 0m);
        var id = await RecordReturnAsync(shop, paid, ReturnPayoutDestination.Refund, Line(paid.LineId), 0m);
        var returned = await LoadReturnAsync(id);
        Assert.Equal(0m, returned.DueReductionAmount);
        Assert.Equal(118m, returned.PayoutAmount);
        Assert.Equal(118m, returned.CustomerBalanceAfter);
    }

    private static void AssertCreditedBills(XElement voucher, Dictionary<string, decimal> expected, decimal sign)
    {
        var bills = voucher.Descendants("BILLALLOCATIONS.LIST").ToList();
        Assert.Equal(expected.Count, bills.Count);
        foreach (var (number, amount) in expected)
        {
            var bill = Assert.Single(bills, b => (string?)b.Element("NAME") == number);
            Assert.Equal("Agst Ref", (string?)bill.Element("BILLTYPE"));
            Assert.Equal(sign * amount, (decimal?)bill.Element("AMOUNT"));
        }
    }

    private static async Task<Dictionary<string, decimal>> OpeningBillsAsync(Shop shop, DateOnly asOf)
    {
        using var response = await SendAsync(shop, HttpMethod.Post, $"/api/exports/tally/opening-balances?asOf={asOf:yyyy-MM-dd}");
        var content = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, content);
        return XDocument.Parse(content).Descendants("BILLALLOCATIONS.LIST")
            .ToDictionary(row => (string)row.Element("NAME")!, row => (decimal)row.Element("OPENINGBALANCE")!);
    }

    private static async Task AssertIncomingCreditAsync(Shop shop, SoldSale target, string? number)
    {
        using var response = await SendAsync(shop, HttpMethod.Post, $"/api/sales/{target.SaleId}/cancellation-preview");
        response.EnsureSuccessStatusCode();
        var preview = await response.Content.ReadFromJsonAsync<JsonElement>();
        var reasons = preview.GetProperty("reasons").EnumerateArray().ToList();
        Assert.DoesNotContain(reasons, reason => reason.GetProperty("code").GetString() == "SaleCancellation.CollectionsRequireReview");
        var incoming = reasons.Where(reason => reason.GetProperty("code").GetString() == "SaleCancellation.IncomingReturnCredit");
        if (number is null)
        {
            Assert.Empty(incoming);
            return;
        }

        Assert.False(preview.GetProperty("eligible").GetBoolean());
        var reason = Assert.Single(incoming);
        Assert.Equal(number, reason.GetProperty("returnNumbers").GetString());
        Assert.Contains(number, reason.GetProperty("message").GetString(), StringComparison.Ordinal);
    }
}
