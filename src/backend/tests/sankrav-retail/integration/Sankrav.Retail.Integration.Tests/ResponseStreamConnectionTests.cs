using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Integration.Tests;

/// <summary>
/// Every batch of a guarded stream takes a connection of its own for the access check. A pool of one
/// connection therefore serves a stream only if reading the rows holds none while a batch is sent.
/// </summary>
[Collection("Integration Tests")]
public sealed class ResponseStreamConnectionTests(PostgreSqlTestFixture fixture) : IAsyncLifetime, IDisposable
{
    // Three pages, with page boundaries falling inside runs of equal names.
    private const int RowCount = 1_201;
    private readonly ApiWebApplicationFactory _factory = new(fixture, maxPoolSize: 1);
    private HttpClient _client = null!;
    private Guid _shop;

    public async ValueTask InitializeAsync()
    {
        await _factory.InitializeAsync();
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var enrolled = await _client.SignInAsync($"stream-{Guid.NewGuid():N}@test.com", "Stream Reader");
        enrolled.EnsureSuccessStatusCode();
        Authorize(await enrolled.Content.ReadFromJsonAsync<JsonElement>());
        using var created = await _client.PostAsJsonAsync(
            "/api/shops",
            new { name = "Stream", address = "Road", city = "City", state = "Karnataka", pincode = "560001" });
        created.EnsureSuccessStatusCode();
        var scope = await created.Content.ReadFromJsonAsync<JsonElement>();
        Authorize(scope);
        _shop = scope.GetProperty("activeShopId").GetGuid();
    }

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Catalogue_StreamsEveryItemOnceInNameOrder_FromASingleConnectionPool()
    {
        await using var db = OpenOwner();
        db.AddRange(Enumerable.Range(0, RowCount).Select(index =>
            Item.Create(_shop, NameOf(index), null, "pcs", $"B{index:00000}", true, Guid.NewGuid())));
        await db.SaveChangesAsync();
        var expected = await db.Items.Where(item => item.ShopId == _shop)
            .OrderBy(item => item.Name)
            .ThenBy(item => item.Id)
            .Select(item => item.Id)
            .ToArrayAsync();

        var records = await ReadStreamAsync("/api/items/stream");

        Assert.Equal(RowCount, expected.Length);
        Assert.Equal(expected, records.Select(record => record.GetProperty("itemId").GetGuid()));
    }

    [Fact]
    public async Task OfflineSnapshot_StreamsEveryCustomerAndServiceOnce_FromASingleConnectionPool()
    {
        await using var db = OpenOwner();
        db.AddRange(Enumerable.Range(0, RowCount).Select(index =>
            Customer.Create(_shop, NameOf(index), $"{index:0000000000}", null)));
        db.AddRange(Enumerable.Range(0, RowCount).Select(index =>
            Service.Create(_shop, $"S{index:00000}", $"Service {index:00000}", null, 1m, null, 0m, false, true, Guid.NewGuid())));
        await db.SaveChangesAsync();

        var records = await ReadStreamAsync("/api/sales/offline-snapshot/stream");

        var types = records.CountBy(record => record.GetProperty("type").GetString()!).ToDictionary();
        Assert.Equal(RowCount, types["customer"]);
        Assert.Equal(RowCount, types["service"]);
        Assert.Equal("complete", records[^1].GetProperty("type").GetString());
        Assert.Equal(RowCount, records.Where(record => record.GetProperty("type").GetString() == "customer")
            .Select(record => record.GetProperty("customer").GetProperty("customerId").GetGuid())
            .Distinct()
            .Count());
    }

    private static string NameOf(int index) => $"Name {index / 400}";

    private async Task<List<JsonElement>> ReadStreamAsync(string path)
    {
        using var response = await _client.GetAsync(path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        return body.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => JsonElement.Parse(line)).ToList();
    }

    private ApplicationDbContext OpenOwner() => new(new DbContextOptionsBuilder<ApplicationDbContext>()
        .UseNpgsql(_factory.MigratorConnectionString)
        .UseSnakeCaseNamingConvention()
        .Options);

    private void Authorize(JsonElement session) =>
        _client.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
}
