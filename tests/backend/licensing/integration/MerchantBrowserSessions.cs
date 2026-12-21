using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Sankrav.Retail.Admin.Integration.Tests;

/// <summary>Loopback Playwright fixture only. All admission goes through the common synthetic account protocol.</summary>
internal sealed class MerchantBrowserSessions(MerchantStartupProbeFactory factory) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        // A terminal branch keeps the fixture authorization independent of all normal
        // request processing. No request can fall through from this branch to Retail.
        app.Map("/api/test-fixture/merchant-session", branch => branch.Run(IssueAsync));
        next(app);
    };

    private async Task IssueAsync(HttpContext context)
    {
        var request = context.Request;
        if (!MerchantAccountBrowser.Authorized(context) || !HttpMethods.IsPost(request.Method) || request.Path.HasValue)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        var actor = await request.ReadFromJsonAsync<FixtureActor>(context.RequestAborted);
        ArgumentNullException.ThrowIfNull(actor);
        using var session = await factory.SignInAsync(actor.Email, "Billing Fixture");
        context.Response.Headers.CacheControl = "no-store";
        context.Response.ContentType = "application/json";
        await session.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
    }

    private sealed record FixtureActor(string Email);
}
