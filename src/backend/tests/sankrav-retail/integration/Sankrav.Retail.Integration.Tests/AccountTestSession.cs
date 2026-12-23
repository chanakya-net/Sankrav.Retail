using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sankrav.Identity.Client;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Integration.Tests;

public static class AccountTestSession
{
    internal static readonly ConditionalWeakTable<HttpClient, WebApplicationFactory<Program>> Factories = [];

    internal static readonly ConditionalWeakTable<WebApplicationFactory<Program>, Func<WebApplicationFactoryClientOptions, HttpClient>>
        BrowserFactories = [];

    public static void ConfigureServices(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.RemoveAll<IIdentityProtocolClient>();
        services.RemoveAll<IProductIdentityClient>();
        services.RemoveAll<IInvitationClient>();
        services.AddSingleton<SyntheticAccounts>();
        services.AddSingleton<IIdentityProtocolClient>(s => s.GetRequiredService<SyntheticAccounts>());
        services.AddSingleton<IProductIdentityClient>(s => s.GetRequiredService<SyntheticAccounts>());
        services.AddSingleton<IInvitationClient>(s => s.GetRequiredService<SyntheticAccounts>());
    }

    internal static WebApplicationFactory<Program> Factory(HttpClient client) =>
        Factories.GetValue(client, _ => throw new InvalidOperationException("Test client is not registered."));

    public static Task<HttpResponseMessage> SignInAsync(
        this HttpClient client, string email, string name = "Test User", bool mfa = true, string? handoff = null) =>
        Factory(client).SignInAsync(email, name, mfa, handoff);

    public static async Task<HttpResponseMessage> SignInAsync(
        this WebApplicationFactory<Program> factory, string email, string name = "Test User", bool mfa = true, string? handoff = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        var account = factory.Services.GetRequiredService<SyntheticAccounts>();
        var response = handoff is null
            ? await account.CompleteAsync(factory, name, email, mfa: mfa)
            : await JoinAndSignInAsync(factory, account, name, email, handoff, mfa);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("signed-in", result.GetProperty("outcome").GetString());
        response.Content.Dispose();
        response.Content = JsonContent.Create(result.GetProperty("session"));
        return response;
    }

    private static async Task<HttpResponseMessage> JoinAndSignInAsync(
        WebApplicationFactory<Program> factory,
        SyntheticAccounts account,
        string name,
        string email,
        string handoff,
        bool mfa)
    {
        using var accepted = await account.CompleteAsync(factory, name, email, handoff);
        accepted.EnsureSuccessStatusCode();
        var joined = await accepted.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("joined", joined.GetProperty("outcome").GetString());
        Assert.Equal(JsonValueKind.Null, joined.GetProperty("session").ValueKind);

        using var browser = await SyntheticAccounts.BrowserAsync(factory);
        var (tabSecret, path) = await account.StartAsync(browser, name, email, mfa: mfa);
        await SyntheticAccounts.CallbackAsync(browser, path);
        browser.DefaultRequestHeaders.Add("X-Retail-Joined-User", joined.GetProperty("userId").GetString());
        browser.DefaultRequestHeaders.Add("X-Retail-Joined-Shop", joined.GetProperty("shopId").GetString());
        return await browser.PostAsJsonAsync("/api/identity/complete", new { tabSecret });
    }

    internal static async Task<(Guid Id, string Token)> ReadInvitationAsync(WebApplicationFactory<Program> factory, string email)
    {
        var accounts = factory.Services.GetRequiredService<SyntheticAccounts>();
        var token = await accounts.HandoffAsync(factory, email);
        Assert.True(Sankrav.Identity.Contracts.InvitationHandoff.TryDecode(token, out var handoff));
        return (handoff.Invitation.Offer.InvitationId, token);
    }

    internal static async Task<HttpResponseMessage> SeedVerifiedStaffAsync(this HttpClient client, HttpRequestMessage request)
    {
        var values = await request.Content!.ReadFromJsonAsync<JsonElement>();
        var email = values.GetProperty("email").GetString()!;
        var name = $"{values.GetProperty("firstName").GetString()} {values.GetProperty("lastName").GetString()}";
        using var session = await client.SignInAsync(email, name);
        using var scope = Factory(client).Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var normalized = email.ToLowerInvariant();
        var user = await db.Users.SingleAsync(u => u.Email == normalized);
        var role = Enum.Parse<ShopRole>(values.GetProperty("role").GetString()!);
        foreach (var shop in values.GetProperty("shopIds").EnumerateArray())
        {
            var membership = ShopMembership.Create(shop.GetGuid(), user.Id, role, false);
            user.AddShopMembership(membership);
            db.ShopMemberships.Add(membership);
        }

        await db.SaveChangesAsync();
        return new HttpResponseMessage(HttpStatusCode.Created) { Content = JsonContent.Create(new { userId = user.Id, email }) };
    }
}
