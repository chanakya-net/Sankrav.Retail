using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Integration.Tests;

/// <summary>
/// Expenses, supplier ledgers and bank accounts are for owners and managers. Staff keep the names
/// they pick from, without the amounts and account numbers beside them.
/// </summary>
[Collection("Integration Tests")]
public sealed class StaffFinancialReadTests(PostgreSqlTestFixture fixture) : IAsyncLifetime
{
    private static readonly CancellationToken Ct = TestContext.Current.CancellationToken;
    private readonly ApiWebApplicationFactory _factory = new(fixture);

    public ValueTask InitializeAsync() => _factory.InitializeAsync();

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    [Fact]
    public async Task StaffCannotReadExpensesSupplierLedgersOrBankAccounts()
    {
        var shop = await ArrangeAsync();
        using var staff = await MemberAsync(shop.Id, ShopRole.Staff);
        using var manager = await MemberAsync(shop.Id, ShopRole.Manager);

        foreach (var path in new[]
        {
            "/api/expenses",
            "/api/expenses/categories",
            $"/api/expenses/{shop.Expense}",
            $"/api/suppliers/{shop.Supplier}/ledger",
            "/api/bank-accounts",
        })
        {
            using var refused = await staff.GetAsync(path, Ct);
            using var allowed = await manager.GetAsync(path, Ct);

            Assert.True(refused.StatusCode == HttpStatusCode.Forbidden, $"{path} answered staff {(int)refused.StatusCode}.");
            Assert.True(allowed.IsSuccessStatusCode, $"{path} answered a manager {(int)allowed.StatusCode}.");
        }
    }

    [Theory]
    [InlineData(ShopRole.Manager, true)]
    [InlineData(ShopRole.Staff, false)]
    public async Task SupplierNamesReachEveryMemberButBalancesOnlyOwnersAndManagers(ShopRole role, bool seesBalances)
    {
        var shop = await ArrangeAsync();
        using var member = await MemberAsync(shop.Id, role);

        var list = await member.GetFromJsonAsync<JsonElement>("/api/suppliers?include_system=false", Ct);
        var directory = await member.GetFromJsonAsync<JsonElement>("/api/suppliers/directory?include_system=false", Ct);
        var detail = await member.GetFromJsonAsync<JsonElement>($"/api/suppliers/{shop.Supplier}", Ct);

        foreach (var supplier in new[] { list[0], directory.GetProperty("items")[0], detail })
        {
            Assert.Equal("Fresh Foods", supplier.GetProperty("name").GetString());
            Assert.Equal(seesBalances ? -750m : null, Amount(supplier, "balanceDue"));
        }

        var summary = directory.GetProperty("summary");
        Assert.Equal(1, summary.GetProperty("totalSuppliers").GetInt32());
        Assert.Equal(seesBalances ? 0m : null, Amount(summary, "pendingPayables"));
    }

    [Theory]
    [InlineData(ShopRole.Manager, true)]
    [InlineData(ShopRole.Staff, false)]
    public async Task ShopDetailsShowTheBankAccountOnlyToOwnersAndManagers(ShopRole role, bool seesBank)
    {
        var shop = await ArrangeAsync();
        using var member = await MemberAsync(shop.Id, role);

        var details = await member.GetFromJsonAsync<JsonElement>($"/api/shops/{shop.Id}", Ct);

        Assert.Equal("Main", details.GetProperty("name").GetString());
        Assert.Equal(seesBank ? "SBI" : null, details.GetProperty("bankName").GetString());
        Assert.Equal(seesBank ? "123456789012" : null, details.GetProperty("bankAccountNumber").GetString());
        Assert.Equal(seesBank ? "Savings" : null, details.GetProperty("bankAccountType").GetString());
        Assert.Equal(seesBank ? "SBIN0001234" : null, details.GetProperty("ifscCode").GetString());
        Assert.Equal(seesBank ? "Asha" : null, details.GetProperty("accountHolderName").GetString());
    }

    private static decimal? Amount(JsonElement source, string property) =>
        source.GetProperty(property) is { ValueKind: JsonValueKind.Number } amount ? amount.GetDecimal() : null;

    private async Task<(Guid Id, Guid Supplier, Guid Expense)> ArrangeAsync()
    {
        using var owner = await SignedInAsync();
        var created = await PostAsync(owner, "/api/shops", new
        {
            name = "Main",
            address = "42 MG Road",
            city = "Bengaluru",
            state = "Karnataka",
            pincode = "560001",
        });
        owner.DefaultRequestHeaders.Authorization = new("Bearer", created.GetProperty("accessToken").GetString());
        var shop = created.GetProperty("activeShopId").GetGuid();

        using var bank = await owner.PutAsJsonAsync($"/api/shops/{shop}/bank-details", new
        {
            bankName = "SBI",
            accountNumber = "123456789012",
            accountType = "Savings",
            ifscCode = "SBIN0001234",
            accountHolderName = "Asha",
        }, Ct);
        bank.EnsureSuccessStatusCode();
        var supplier = (await PostAsync(owner, "/api/suppliers", new
        {
            name = "Fresh Foods",
            address = "1 Test St",
            city = "Bengaluru",
            stateCode = "29",
            pin = "560001",
            isActive = true,
            isPreferred = false,
        })).GetProperty("supplierId").GetGuid();
        await PostAsync(owner, $"/api/suppliers/{supplier}/payments", new
        {
            amount = 750m,
            paymentDate = "2026-04-01",
            operationKey = $"supplier-pay-{Guid.NewGuid():N}",
        });
        var expense = await PostAsync(owner, "/api/expenses", new
        {
            categoryName = "Rent",
            amount = 20m,
            paidTo = "Landlord",
            expenseDate = "2026-04-01",
        });
        return (shop, supplier, expense.GetProperty("id").GetGuid());
    }

    private async Task<HttpClient> MemberAsync(Guid shop, ShopRole role)
    {
        var email = $"{Guid.NewGuid():N}@example.test";
        using (var enrolled = await _factory.SignInAsync(email))
        {
            var user = (await enrolled.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("user").GetProperty("id").GetGuid();
            await using var scope = _factory.Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Add(ShopMembership.Create(shop, user, role, isDefault: true));
            await db.SaveChangesAsync(Ct);
        }

        return await SignedInAsync(email);
    }

    private async Task<HttpClient> SignedInAsync(string? email = null)
    {
        using var response = await _factory.SignInAsync(email ?? $"{Guid.NewGuid():N}@example.test");
        var session = await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", session.GetProperty("accessToken").GetString());
        return client;
    }

    private static async Task<JsonElement> PostAsync(HttpClient client, string path, object body)
    {
        using var response = await client.PostAsJsonAsync(path, body, Ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }
}
