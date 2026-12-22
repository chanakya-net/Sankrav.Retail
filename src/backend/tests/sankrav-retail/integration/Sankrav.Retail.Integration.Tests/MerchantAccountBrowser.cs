using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Sankrav.Retail.Integration.Tests;

public sealed class MerchantAccountBrowser : IStartupFilter
{
    internal static string FixtureKey { get; } = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    internal static bool Authorized(HttpContext context) =>
        context.Connection.RemoteIpAddress is { } peer
        && IPAddress.IsLoopback(peer)
        && context.Request.Headers["X-Retail-Fixture"] == FixtureKey;

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        ArgumentNullException.ThrowIfNull(next);
        return app =>
        {
            app.Use((context, pipeline) =>
            {
                if (Authorized(context) && context.Request.Host.Value == "retail.sankrav.test:9443")
                {
                    context.Request.Scheme = Uri.UriSchemeHttps;
                }
                return pipeline(context);
            });
            next(app);
        };
    }

    public static void ConfigureBrowser(WebApplicationFactory<Program> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        var server = factory.Services.GetRequiredService<IServer>();
        if (server is TestServer)
        {
            return;
        }

        var addresses = server.Features.Get<IServerAddressesFeature>()!;
        var loopback = new Uri(Assert.Single(addresses.Addresses));
        Assert.True(loopback.IsLoopback);
        AccountTestSession.BrowserFactories.AddOrUpdate(factory, options =>
            new HttpClient(new LoopbackBrowser(loopback)) { BaseAddress = options.BaseAddress });
    }

    // The browser sees the synthetic public HTTPS origin. Only the test transport connects to
    // Kestrel's ephemeral loopback port. Cookie policy still applies to the original HTTPS URI.
    private sealed class LoopbackBrowser : DelegatingHandler
    {
        private readonly Uri _loopback;
        internal LoopbackBrowser(Uri loopback)
        {
            _loopback = loopback;
            InnerHandler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false, UseProxy = false };
        }

        private readonly CookieContainer _cookies = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var origin = request.RequestUri!;
            Assert.Equal("https://retail.sankrav.test:9443", origin.GetLeftPart(UriPartial.Authority));
            var cookies = _cookies.GetCookieHeader(origin);
            if (cookies.Length > 0)
            {
                request.Headers.Add("Cookie", cookies);
            }

            request.RequestUri = new Uri(_loopback, origin.PathAndQuery);
            Assert.True(request.RequestUri.IsLoopback);
            request.Headers.Host = origin.Authority;
            request.Headers.Add("X-Retail-Fixture", FixtureKey);
            var response = await base.SendAsync(request, cancellationToken);
            if (response.Headers.TryGetValues("Set-Cookie", out var values))
            {
                foreach (var cookie in values)
                {
                    _cookies.SetCookies(origin, cookie);
                }
            }

            return response;
        }
    }
}
