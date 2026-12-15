using System.Net;
using Polly;
using Polly.Retry;

namespace Sankrav.Retail.Infrastructure.Services;

/// <summary>
/// The retry policy shared by the outbound HSN and product lookup clients: two exponential retries
/// on transport failures, timeouts, 408, 429 and 5xx responses.
/// </summary>
internal static class ExternalLookupResilience
{
    public static ResiliencePipelineBuilder<HttpResponseMessage> AddTransientRetry(
        this ResiliencePipelineBuilder<HttpResponseMessage> builder) =>
        builder.AddRetry(new RetryStrategyOptions<HttpResponseMessage>
        {
            MaxRetryAttempts = 2,
            Delay = TimeSpan.FromMilliseconds(150),
            BackoffType = DelayBackoffType.Exponential,
            ShouldHandle = TransientFailures(),
        });

    public static PredicateBuilder<HttpResponseMessage> TransientFailures() =>
        new PredicateBuilder<HttpResponseMessage>()
            .Handle<HttpRequestException>()
            .Handle<TaskCanceledException>()
            .HandleResult(static response =>
                response.StatusCode == HttpStatusCode.RequestTimeout
                || response.StatusCode == HttpStatusCode.TooManyRequests
                || (int)response.StatusCode >= 500);
}
