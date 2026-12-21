using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Sankrav.Retail.Api.Controllers;
using Sankrav.Retail.Api.Middleware.RateLimiting;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Retail.Infrastructure.Options;
using Sankrav.Retail.Infrastructure.Services.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;
using Xunit;

namespace Sankrav.Retail.Integration.Tests;

public sealed partial class RateLimitIntegrationTests
{
    private WebApplicationFactory<Program> CreateRateLimitFactory(
        Dictionary<string, string?>? configuration = null,
        Action<IServiceCollection>? configureServices = null)
        => _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, configBuilder) =>
            {
                configBuilder.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["RateLimiting:Limit"] = "2",
                    ["RateLimiting:PeriodInMinutes"] = "1",
                    ["RateLimiting:BackoffMinutes"] = "3"
                });
                if (configuration is not null)
                {
                    configBuilder.AddInMemoryCollection(configuration);
                }
            });

            builder.ConfigureServices(services =>
            {
                services.AddControllers()
                    .AddApplicationPart(typeof(RateLimitTestController).Assembly);

                services.RemoveAll<IAtomicRateLimitStore>();
                services.AddSingleton<IAtomicRateLimitStore, PostgresRateLimitStore>();
                configureServices?.Invoke(services);
            });
        });

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string url, object body, string peer)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Add(RateLimitTestPeers.Header, peer);
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> GetAsync(HttpClient client, string url, string peer, string? forwardedFor = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add(RateLimitTestPeers.Header, peer);
        if (forwardedFor is not null)
        {
            request.Headers.Add("X-Forwarded-For", forwardedFor);
        }

        return await client.SendAsync(request);
    }

    /// <summary>
    /// Everything a caller can observe except the per-request trace id: status, the limit headers,
    /// and the body's title, detail and message, with Retry-After apart because it is a countdown.
    /// </summary>
    private async Task<List<string>> ReadBucketsAsync()
    {
        await using var connection = new NpgsqlConnection(_factory.MigratorConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT policy_id || ' ' || bucket_key FROM rate_limit_buckets", connection);
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<string>();
        while (await reader.ReadAsync())
        {
            rows.Add(reader.GetString(0));
        }

        return rows;
    }
}
