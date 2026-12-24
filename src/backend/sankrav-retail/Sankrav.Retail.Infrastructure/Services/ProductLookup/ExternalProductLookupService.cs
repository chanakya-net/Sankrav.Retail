using System.Net.Http.Json;
using System.Text.Json;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Infrastructure.Options;
using Microsoft.Extensions.Options;
using Polly;
using Polly.CircuitBreaker;

namespace Sankrav.Retail.Infrastructure.Services.ProductLookup;

/// <summary>
/// Registered as a singleton so every request shares one circuit breaker; Polly pipelines are thread-safe.
/// The lookup service accepts the API key alone, so the caller's bearer token never leaves this API.
/// </summary>
internal sealed class ExternalProductLookupService(
    IHttpClientFactory httpClientFactory,
    IOptions<ProductLookupOptions> options,
    IOptions<CircuitBreakerOptions> circuitBreakerOptions)
    : IExternalProductLookupService
{
    public const string HttpClientName = "ExternalProductLookup";

    private readonly IHttpClientFactory _httpClientFactory = httpClientFactory;
    private readonly ProductLookupOptions _options = options.Value;

    private readonly ResiliencePipeline<HttpResponseMessage> _resiliencePipeline =
        new ResiliencePipelineBuilder<HttpResponseMessage>()
            .AddTransientRetry()
            .AddCircuitBreaker(new CircuitBreakerStrategyOptions<HttpResponseMessage>
            {
                FailureRatio = 0.5,
                SamplingDuration = TimeSpan.FromSeconds(circuitBreakerOptions.Value.SamplingDurationSeconds),
                MinimumThroughput = circuitBreakerOptions.Value.MinimumThroughput,
                BreakDuration = TimeSpan.FromSeconds(circuitBreakerOptions.Value.BreakDurationSeconds),
                ShouldHandle = CountsAgainstCircuit,
            })
            .Build();

    private static readonly Func<CircuitBreakerPredicateArguments<HttpResponseMessage>, ValueTask<bool>> IsTransientFailure =
        ExternalLookupResilience.TransientFailures();

    /// <summary>A caller who gives up says nothing about the service, so it must not open the circuit for everyone.</summary>
    private static ValueTask<bool> CountsAgainstCircuit(CircuitBreakerPredicateArguments<HttpResponseMessage> args) =>
        args.Context.CancellationToken.IsCancellationRequested ? ValueTask.FromResult(false) : IsTransientFailure(args);

    public async Task<ErrorOr<ExternalProductLookupResult?>> LookupByBarcodeAsync(
        string barcode,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            return (ExternalProductLookupResult?)null;
        }

        HttpResponseMessage response;
        try
        {
            var httpClient = _httpClientFactory.CreateClient(HttpClientName);
            response = await _resiliencePipeline.ExecuteAsync(
                async token =>
                {
                    using var request = CreateLookupRequest(barcode);
                    return await httpClient.SendAsync(request, token);
                },
                cancellationToken);
        }
        catch (BrokenCircuitException)
        {
            return Errors.ProductLookup.CircuitOpen;
        }
        catch (HttpRequestException)
        {
            return Errors.ProductLookup.RequestFailed;
        }
        catch (TaskCanceledException)
        {
            return Errors.ProductLookup.Timeout;
        }

        using var responseDisposable = response;

        if (!response.IsSuccessStatusCode)
        {
            return Errors.ProductLookup.Failed((int)response.StatusCode);
        }

        await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        try
        {
            using var document = await JsonDocument.ParseAsync(responseStream, cancellationToken: cancellationToken);
            return ParseLookupResponse(document.RootElement, barcode);
        }
        catch (JsonException)
        {
            return Errors.ProductLookup.InvalidResponse;
        }
    }

    private static ErrorOr<ExternalProductLookupResult?> ParseLookupResponse(JsonElement root, string barcode)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return Errors.ProductLookup.InvalidResponse;
        }

        var normalizedBarcode = barcode.Trim();
        if (!TryGetProductsProperty(root, out var productsArray))
        {
            return Errors.ProductLookup.InvalidResponse;
        }

        foreach (var product in productsArray.EnumerateArray())
        {
            if (product.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var candidateBarcode = GetStringProperty(product, "barcode");
            if (!string.Equals(candidateBarcode, normalizedBarcode, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var productName = GetStringProperty(product, "name");
            if (string.IsNullOrWhiteSpace(productName))
            {
                return (ExternalProductLookupResult?)null;
            }

            return new ExternalProductLookupResult(
                productName.Trim(),
                Description: null,
                Uom: null);
        }

        if (TryGetNotFoundProperty(root, out var notFoundArray))
        {
            foreach (var notFound in notFoundArray.EnumerateArray())
            {
                if (notFound.ValueKind == JsonValueKind.String
                    && string.Equals(notFound.GetString(), normalizedBarcode, StringComparison.OrdinalIgnoreCase))
                {
                    return (ExternalProductLookupResult?)null;
                }
            }
        }

        return (ExternalProductLookupResult?)null;
    }

    private static bool TryGetProductsProperty(JsonElement root, out JsonElement products)
    {
        products = default;
        foreach (var property in root.EnumerateObject())
        {
            if (!string.Equals(property.Name, "products", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (property.Value.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            products = property.Value;
            return true;
        }

        return false;
    }

    private static bool TryGetNotFoundProperty(JsonElement root, out JsonElement notFound)
    {
        notFound = default;
        foreach (var property in root.EnumerateObject())
        {
            if (!string.Equals(property.Name, "notFound", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (property.Value.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            notFound = property.Value;
            return true;
        }

        return false;
    }

    private static string? GetStringProperty(JsonElement element, string propertyName)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in element.EnumerateObject())
        {
            if (!string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            return property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : null;
        }

        return null;
    }

    private HttpRequestMessage CreateLookupRequest(string barcode)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, _options.LookupPath)
        {
            Content = JsonContent.Create(new LookupRequest([barcode])),
        };

        request.Headers.TryAddWithoutValidation("X-API-Key", _options.ApiKey);
        return request;
    }

    private sealed record LookupRequest(IReadOnlyList<string> Barcodes);
}
