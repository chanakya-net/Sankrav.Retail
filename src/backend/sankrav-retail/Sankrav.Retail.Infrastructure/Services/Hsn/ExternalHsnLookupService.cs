using System.Net.Http.Json;
using System.Text.Json;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Infrastructure.Options;
using Microsoft.Extensions.Options;
using Polly;

namespace Sankrav.Retail.Infrastructure.Services.Hsn;

internal sealed class ExternalHsnLookupService(
    IHttpClientFactory httpClientFactory,
    IOptions<HsnServiceOptions> options)
    : IExternalHsnLookupService
{
    private const string HttpClientName = "HsnService";

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly IHttpClientFactory _httpClientFactory = httpClientFactory;
    private readonly HsnServiceOptions _options = options.Value;

    private readonly ResiliencePipeline<HttpResponseMessage> _resiliencePipeline =
        new ResiliencePipelineBuilder<HttpResponseMessage>()
            .AddTransientRetry()
            .Build();

    public async Task<ErrorOr<ApiResponse<IReadOnlyList<ExternalHsnSuggestion>>>> LookupAsync(
        string productName,
        CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            var httpClient = _httpClientFactory.CreateClient(HttpClientName);
            response = await _resiliencePipeline.ExecuteAsync(
                async token => await httpClient.PostAsJsonAsync(
                    _options.LookupPath,
                    new LookupRequest(productName),
                    SerializerOptions,
                    token),
                cancellationToken);
        }
        catch (HttpRequestException)
        {
            return Errors.HsnLookup.RequestFailed;
        }
        catch (TaskCanceledException)
        {
            return Errors.HsnLookup.Timeout;
        }

        using var responseDisposable = response;

        if (!response.IsSuccessStatusCode)
        {
            return Errors.HsnLookup.Failed((int)response.StatusCode);
        }

        await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        try
        {
            var apiResponse = await JsonSerializer.DeserializeAsync<ApiResponse<IReadOnlyList<ExternalHsnSuggestion>>>(
                responseStream,
                SerializerOptions,
                cancellationToken);

            if (apiResponse is null)
            {
                return Errors.HsnLookup.InvalidResponse;
            }

            return apiResponse;
        }
        catch (JsonException)
        {
            return Errors.HsnLookup.InvalidResponse;
        }
    }

    private sealed record LookupRequest(string ProductName);
}
