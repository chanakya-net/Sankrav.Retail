using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Options;
using Sankrav.Identity.AspNetCore;
using Sankrav.Identity.Client;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Infrastructure.Account;
using Sankrav.Retail.Shared.Web.PublicErrors;

namespace Sankrav.Retail.Api.Account;

internal static class AccountRoutes
{
    internal static void UseAccounts(this WebApplication app)
    {
        var settings = app.Services.GetRequiredService<AccountSettings>();
        app.Use(async (http, next) =>
        {
            try
            {
                if (await AllowAsync(http, settings))
                {
                    await next();
                }
            }
            catch (Exception ex) when (!http.Response.HasStarted && ex is AccountUnavailableException or IdentityClientException)
            {
                http.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                http.Response.Headers.RetryAfter = "5";
                var error = Application.Common.Errors.Errors.Account.AccessUnavailable;
                await http.Response.WriteAsJsonAsync(new PublicError(503, error.Code, error.Description, SafeTraceId.Resolve(http)));
            }
        });

        if (settings.Assigned)
        {
            var endpoints = app.MapGroup(string.Empty);
            ((IEndpointConventionBuilder)endpoints).Add(ConfigureRuntimeRoute);
            endpoints.MapRuntimeSankravIdentity();
            return;
        }

        app.MapGroup(string.Empty)
            .WithMetadata(new LicenceActionAttribute(LicenceAction.Authentication))
            .MapSankravIdentityWeb("/api/identity");
        app.MapGroup(string.Empty)
            .WithMetadata(new LicenceActionAttribute(LicenceAction.InternalService))
            .MapSankravIdentityReceivers();
    }

    private static void ConfigureRuntimeRoute(EndpointBuilder builder)
    {
        // Publish the adapter's browser POSTs at the same paths as file mode, without exposing a second route.
        const string prefix = "/auth/identity/";
        var route = (RouteEndpointBuilder)builder;
        var path = route.RoutePattern.RawText!;
        if (path.StartsWith(prefix, StringComparison.Ordinal))
        {
            route.RoutePattern = RoutePatternFactory.Parse("/api/identity/" + path[prefix.Length..]);
        }

        var receiver = path.StartsWith("/internal/identity/", StringComparison.Ordinal);
        builder.Metadata.Add(new LicenceActionAttribute(receiver ? LicenceAction.InternalService : LicenceAction.Authentication));
    }

    private static async Task<bool> AllowAsync(HttpContext http, AccountSettings settings)
    {
        var request = http.Request;
        var receiver = request.Path.StartsWithSegments("/internal/identity");
        if (receiver != (http.Connection.LocalPort == settings.ReceiverPort))
        {
            http.Response.StatusCode = 404;
            return false;
        }

        if (request.Path.StartsWithSegments("/api/identity"))
        {
            http.Response.Headers["Referrer-Policy"] = "no-referrer";
            if (!request.IsHttps || !string.Equals("https://" + request.Host, settings.PublicOrigin, StringComparison.OrdinalIgnoreCase)
                || request.Headers.Origin.Count > 1
                || request.Headers.Origin.Count == 1 && !string.Equals(request.Headers.Origin[0], settings.PublicOrigin,
                    StringComparison.OrdinalIgnoreCase))
            {
                http.Response.StatusCode = 400;
                return false;
            }

            if (IsStart(request) && (!await http.RequestServices.GetRequiredService<StartLimit>().CheckAsync(http)
                || !await BindBrowserAsync(http)))
            {
                return false;
            }
        }
        else if (!receiver)
        {
            return true;
        }

        // Publisher checks reachability with HEAD before a registration exists.
        if (settings.Assigned && !HttpMethods.IsHead(request.Method)
            && !AccountSettings.ValidClient(http.RequestServices.GetRequiredService<IOptions<IdentityClientOptions>>().Value))
        {
            throw new AccountUnavailableException();
        }

        return true;
    }

    private static async Task<bool> BindBrowserAsync(HttpContext http)
    {
        var request = http.Request;
        var cookie = request.Cookies[AppAttempts.Cookie];
        if (!AppAttempts.Valid(cookie) || !request.HasJsonContentType()
            || !string.Equals(request.Path.Value?.TrimEnd('/'), "/api/identity/start", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Inspect only the bounded start flags. The package still validates the exact request and CSRF token.
        var bytes = new byte[2049];
        request.EnableBuffering(2049, 2049);
        var size = await request.Body.ReadAtLeastAsync(bytes, bytes.Length, false, http.RequestAborted);
        request.Body.Position = 0;
        if (size < bytes.Length)
        {
            try
            {
                using var body = System.Text.Json.JsonDocument.Parse(bytes.AsMemory(0, size));
                var root = body.RootElement;
                if (root.ValueKind == System.Text.Json.JsonValueKind.Object && root.TryGetProperty("returnPage", out var page)
                    && page.ValueKind == System.Text.Json.JsonValueKind.String && page.GetString() == "/app-return")
                {
                    var hash = AccountTokens.HashToken(cookie!);
                    var shared = root.TryGetProperty("sharedDevice", out var flag) && flag.ValueKind == System.Text.Json.JsonValueKind.True;
                    var fresh = root.TryGetProperty("forceFresh", out var force) && force.ValueKind == System.Text.Json.JsonValueKind.True;
                    http.RequestServices.GetRequiredService<AppCorrelation>().Start = shared ? hash + "!" : fresh ? hash + "+" : hash;
                }

                return true;
            }
            catch (System.Text.Json.JsonException)
            {
                // Return the same neutral malformed-request response as the package.
            }
        }

        http.Response.StatusCode = 400;
        return false;
    }

    private static bool IsStart(HttpRequest request)
    {
        var path = request.Path.Value?.TrimEnd('/');
        return string.Equals(path, "/api/identity/start", StringComparison.OrdinalIgnoreCase)
            || string.Equals(path, "/api/identity/invitation", StringComparison.OrdinalIgnoreCase);
    }
}
