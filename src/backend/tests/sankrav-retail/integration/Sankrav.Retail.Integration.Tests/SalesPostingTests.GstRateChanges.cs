using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.ValueObjects;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Sankrav.Retail.Integration.Tests;

public sealed partial class SalesPostingTests
{
    [Fact]
    public async Task ChangedGstRate_IsPostedForAManagerAndRefusedForStaff()
    {
        using var client = CreateClient();
        var ownerToken = await CreateShopAsync(client, await RegisterAsync(client));
        var shopId = await GetShopIdFromTokenAsync(client, ownerToken);
        var staffToken = await LoginAsync(client, (await AddShopUserAsync(client, ownerToken, shopId, "Staff")).Email);
        var managerToken = await LoginAsync(client, (await AddShopUserAsync(client, ownerToken, shopId, "Manager")).Email);
        var barcode = UniqueBarcode();
        var batchId = (await AddInventoryAsync(client, ownerToken, barcode, "B-001", 50m))
            .GetProperty("inventoryBatchId").GetGuid();

        using var preview = await PostWithRateAsync(client, staffToken, "/api/sales/preview", barcode, batchId, 5m);
        await AssertRateChangeRefusedAsync(preview, ownRate: 18m);
        using var refused = await PostWithRateAsync(client, staffToken, "/api/sales", barcode, batchId, 5m);
        await AssertRateChangeRefusedAsync(refused, ownRate: 18m);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.False(await db.Sales.IgnoreQueryFilters().AnyAsync(sale => sale.ShopId == shopId));
        }

        using var managerPreview = await PostWithRateAsync(client, managerToken, "/api/sales/preview", barcode, batchId, 5m);
        Assert.Equal(HttpStatusCode.OK, managerPreview.StatusCode);
        using var posted = await PostWithRateAsync(client, managerToken, "/api/sales", barcode, batchId, 5m);
        Assert.Equal(HttpStatusCode.Created, posted.StatusCode);
    }

    [Fact]
    public async Task StaffSale_AtTheProductsCurrentGstRate_IsPostedRightAfterTheRateChanges()
    {
        using var client = CreateClient();
        var ownerToken = await CreateShopAsync(client, await RegisterAsync(client));
        var shopId = await GetShopIdFromTokenAsync(client, ownerToken);
        var staffToken = await LoginAsync(client, (await AddShopUserAsync(client, ownerToken, shopId, "Staff")).Email);
        var barcode = UniqueBarcode();
        var batchId = (await AddInventoryAsync(client, ownerToken, barcode, "B-001", 50m))
            .GetProperty("inventoryBatchId").GetGuid();

        using var before = await PostWithRateAsync(client, staffToken, "/api/sales", barcode, batchId, 18m);
        Assert.Equal(HttpStatusCode.Created, before.StatusCode);

        await RepriceBatchAsync(client, ownerToken, batchId, salesPrice: 100m, mrp: 120m, taxRatePercent: 5m);
        using var stale = await PostWithRateAsync(client, staffToken, "/api/sales/preview", barcode, batchId, 12m);
        await AssertRateChangeRefusedAsync(stale, ownRate: 5m);
        using var after = await PostWithRateAsync(client, staffToken, "/api/sales", barcode, batchId, 5m);
        Assert.Equal(HttpStatusCode.Created, after.StatusCode);
    }

    [Fact]
    public async Task OfflineStaffSale_WithAChangedGstRate_IsKeptAndSentForReview()
    {
        using var client = CreateClient();
        var ownerToken = await CreateShopAsync(client, await RegisterAsync(client));
        var shopId = await GetShopIdFromTokenAsync(client, ownerToken);
        var staffToken = await LoginAsync(client, (await AddShopUserAsync(client, ownerToken, shopId, "Staff")).Email);
        var barcode = UniqueBarcode();
        var batchId = (await AddInventoryAsync(client, ownerToken, barcode, "B-001", 50m, taxRatePercent: 5m))
            .GetProperty("inventoryBatchId").GetGuid();
        var invoiceNumber = await FirstLeasedInvoiceNumberAsync(client, ownerToken, "device-1");

        var result = await PostOfflineSaleAsync(
            client,
            staffToken,
            OfflineSalePayload($"offline-{Guid.NewGuid():N}", invoiceNumber, barcode, batchId, calculationVersion: 1));

        Assert.Equal("SyncedWithWarnings", result.GetProperty("status").GetString());
        var saleId = result.GetProperty("saleId").GetGuid();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.True(await db.ReconciliationIssues.IgnoreQueryFilters().AnyAsync(issue =>
            issue.SaleId == saleId && issue.IssueType == ReconciliationIssueType.PricingVariance));
    }

    private static async Task AssertRateChangeRefusedAsync(HttpResponseMessage response, decimal ownRate)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Sale.GstRateChangeNotAllowed", problem.GetProperty("title").GetString());
        var line = Assert.Single(problem.GetProperty("affectedItems").EnumerateArray());
        Assert.Equal(1, line.GetProperty("lineNumber").GetInt32());
        Assert.Equal(ownRate, line.GetProperty("taxRatePercent").GetDecimal());
    }

    private static async Task<HttpResponseMessage> PostWithRateAsync(
        HttpClient client,
        string token,
        string path,
        string barcode,
        Guid batchId,
        decimal taxRatePercent)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(new
        {
            idempotencyKey = $"sale-{Guid.NewGuid():N}",
            paymentMethod = (int)PaymentMethod.Cash,
            paidAmount = 100m + taxRatePercent,
            dueAmount = 0m,
            saleDiscount = new { type = (int)InstantDiscountType.None, value = 0m },
            items = new[]
            {
                new
                {
                    barcode,
                    batchNumber = "B-001",
                    itemName = "Test Item",
                    quantity = 1m,
                    costPrice = 80m,
                    salesPrice = 100m,
                    mrp = 120m,
                    taxRatePercent,
                    isPriceIncludingTax = false,
                    inventoryBatchId = batchId,
                    itemDiscount = new { type = (int)InstantDiscountType.None, value = 0m },
                    clientLineKey = "line-1",
                },
            },
        });
        return await client.SendAsync(request);
    }
}
