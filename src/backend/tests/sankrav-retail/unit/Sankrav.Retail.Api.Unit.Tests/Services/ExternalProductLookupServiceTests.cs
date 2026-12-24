using System.Net;
using System.Net.Http;
using System.Text;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Infrastructure;
using Sankrav.Retail.Infrastructure.Options;
using Sankrav.Retail.Infrastructure.Services.ProductLookup;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Sankrav.Retail.Api.Unit.Tests.Services;

public sealed class ExternalProductLookupServiceTests
{
    [Fact]
    public async Task LookupByBarcodeAsync_WhenLookupSucceeds_ReturnsProductAndSendsOnlyTheApiKey()
    {
        using var handler = new RecordingHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """
                    {
                                            "products": [
                                                { "barcode": "123456", "name": "  Premium Salt  " }
                      ],
                                            "notFound": []
                    }
                    """,
                    Encoding.UTF8,
                    "application/json"),
            }));

        var sut = CreateSut(handler);

        var result = await sut.LookupByBarcodeAsync("123456", CancellationToken.None);

        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal("Premium Salt", result.Value!.ProductName);
        Assert.Null(handler.LastAuthorizationHeader);
        Assert.Equal("dev-api-key-change-in-production", handler.LastApiKeyHeader);
        Assert.Contains("123456", handler.LastRequestBody ?? string.Empty, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LookupByBarcodeAsync_WhenBarcodeIsBlank_ReturnsNullWithoutCallingHttp()
    {
        using var handler = new RecordingHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"products\":[],\"notFound\":[]}", Encoding.UTF8, "application/json"),
            }));

        var sut = CreateSut(handler);

        var result = await sut.LookupByBarcodeAsync("   ", CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Null(result.Value);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task LookupByBarcodeAsync_WhenApiReturnsBadRequest_ReturnsFailureError()
    {
        using var handler = new RecordingHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = new StringContent("{\"error\":\"invalid\"}", Encoding.UTF8, "application/json"),
            }));

        var sut = CreateSut(handler);

        var result = await sut.LookupByBarcodeAsync("123456", CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal("product.lookup.failed", result.FirstError.Code);
    }

    [Fact]
    public async Task LookupByBarcodeAsync_WhenResponsePayloadIsInvalid_ReturnsInvalidResponseError()
    {
        using var handler = new RecordingHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("not-json", Encoding.UTF8, "application/json"),
            }));

        var sut = CreateSut(handler);

        var result = await sut.LookupByBarcodeAsync("123456", CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal("product.lookup.invalid_response", result.FirstError.Code);
    }

    [Fact]
    public async Task LookupByBarcodeAsync_WhenApiReportsBarcodeInNotFound_ReturnsNull()
    {
        using var handler = new RecordingHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """
                    {
                                            "products": [],
                                            "notFound": ["123456"]
                    }
                    """,
                    Encoding.UTF8,
                    "application/json"),
            }));

        var sut = CreateSut(handler);

        var result = await sut.LookupByBarcodeAsync("123456", CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Null(result.Value);
    }

    [Fact]
    public async Task LookupByBarcodeAsync_WhenHttpRequestFails_ReturnsRequestFailedError()
    {
        using var handler = new RecordingHttpMessageHandler((_, _) => throw new HttpRequestException("network down"));

        var sut = CreateSut(handler);

        var result = await sut.LookupByBarcodeAsync("123456", CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal("product.lookup.request_failed", result.FirstError.Code);
    }

    [Fact]
    public async Task LookupByBarcodeAsync_WhenAuthenticatedByApiKeyAlone_Succeeds()
    {
        using var handler = new RecordingHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"products":[{"barcode":"8901234","name":"Organic Dal 1kg"}],"notFound":[]}""",
                    Encoding.UTF8,
                    "application/json"),
            }));

        var sut = CreateSut(handler);

        var result = await sut.LookupByBarcodeAsync("8901234", CancellationToken.None);

        Assert.False(result.IsError);
        Assert.NotNull(result.Value);
        Assert.Equal("Organic Dal 1kg", result.Value!.ProductName);
        Assert.Null(handler.LastAuthorizationHeader);
        Assert.Equal("dev-api-key-change-in-production", handler.LastApiKeyHeader);
    }

    [Fact]
    public async Task LookupByBarcodeAsync_WhenApiKeyIsRejected_ReturnsFailureError()
    {
        using var handler = new RecordingHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)));

        var sut = CreateSut(handler);

        var result = await sut.LookupByBarcodeAsync("8901234", CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal("product.lookup.failed", result.FirstError.Code);
        Assert.Null(handler.LastAuthorizationHeader);
    }

    [Fact]
    public async Task LookupByBarcodeAsync_WhenTheServiceKeepsFailing_StopsCallingItForLaterRequestsToo()
    {
        using var handler = new RecordingHttpMessageHandler((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        await using var provider = CreateProvider(handler);

        var first = await LookupInNewRequestAsync(provider);
        var callsWhenOpened = handler.CallCount;
        var later = await LookupInNewRequestAsync(provider);

        Assert.True(first.IsError);
        Assert.Equal(Errors.ProductLookup.CircuitOpen.Code, later.FirstError.Code);
        Assert.Equal(callsWhenOpened, handler.CallCount);
    }

    [Fact]
    public async Task LookupByBarcodeAsync_WhenCallersGiveUp_KeepsTheServiceAvailableToOthers()
    {
        using var handler = new RecordingHttpMessageHandler(async (_, token) =>
        {
            await Task.Delay(TimeSpan.FromMilliseconds(100), token);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"products":[],"notFound":["123456"]}""", Encoding.UTF8, "application/json"),
            };
        });
        await using var provider = CreateProvider(handler);

        for (var i = 0; i < 5; i++)
        {
            using var abandoned = new CancellationTokenSource(TimeSpan.FromMilliseconds(20));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => LookupInNewRequestAsync(provider, abandoned.Token));
        }

        Assert.Equal(5, handler.CallCount);
        Assert.False((await LookupInNewRequestAsync(provider)).IsError);
    }

    [Fact]
    public async Task LookupByBarcodeAsync_WhenAResponseIsRetried_DisposesIt()
    {
        var responses = new List<DisposalTrackingResponse>();
        using var handler = new RecordingHttpMessageHandler((_, _) =>
        {
            var response = new DisposalTrackingResponse(responses.Count == 0 ? HttpStatusCode.BadGateway : HttpStatusCode.BadRequest);
            responses.Add(response);
            return Task.FromResult<HttpResponseMessage>(response);
        });

        _ = await CreateSut(handler).LookupByBarcodeAsync("123456", CancellationToken.None);

        Assert.Equal(2, responses.Count);
        Assert.All(responses, response => Assert.True(response.IsDisposed));
    }

    private static async Task<ErrorOr<ExternalProductLookupResult?>> LookupInNewRequestAsync(
        ServiceProvider provider,
        CancellationToken cancellationToken = default)
    {
        await using var request = provider.CreateAsyncScope();
        return await request.ServiceProvider.GetRequiredService<IExternalProductLookupService>()
            .LookupByBarcodeAsync("123456", cancellationToken);
    }

    private static ServiceProvider CreateProvider(HttpMessageHandler handler)
    {
        var services = new ServiceCollection();
        services.AddSingleton(Substitute.For<IHostEnvironment>());
        services.AddInfrastructure(new ConfigurationBuilder().Build());
        services.AddHttpClient(ExternalProductLookupService.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new CircuitBreakerOptions
        {
            SamplingDurationSeconds = 30,
            MinimumThroughput = 3,
            BreakDurationSeconds = 30,
        }));
        return services.BuildServiceProvider();
    }

    private static ExternalProductLookupService CreateSut(HttpMessageHandler handler)
    {
#pragma warning disable CA2000 // Keep the transport alive for its consuming client or fixture.
        var client = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost:5209"),
        };
#pragma warning restore CA2000

        var factory = new StubHttpClientFactory(client);
        var options = Microsoft.Extensions.Options.Options.Create(new ProductLookupOptions());
        var circuitBreakerOptions = Microsoft.Extensions.Options.Options.Create(new CircuitBreakerOptions
        {
            SamplingDurationSeconds = 1,
            MinimumThroughput = 100,
            BreakDurationSeconds = 1,
        });

        return new ExternalProductLookupService(factory, options, circuitBreakerOptions);
    }

    private sealed class DisposalTrackingResponse(HttpStatusCode status) : HttpResponseMessage(status)
    {
        public bool IsDisposed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            IsDisposed = true;
            base.Dispose(disposing);
        }
    }

    private sealed class StubHttpClientFactory(HttpClient httpClient) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => httpClient;
    }

    private sealed class RecordingHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        public string? LastAuthorizationHeader { get; private set; }

        public string? LastApiKeyHeader { get; private set; }

        public string? LastRequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            LastAuthorizationHeader = request.Headers.Authorization?.ToString();
            if (request.Headers.TryGetValues("X-API-Key", out var values))
            {
                LastApiKeyHeader = values.FirstOrDefault();
            }

            LastRequestBody = request.Content is null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);

            return await responder(request, cancellationToken);
        }
    }
}
