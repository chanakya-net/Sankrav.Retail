using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace Sankrav.Retail.Admin.Integration.Tests;

/// <summary>Loopback Playwright fixture only. All admission goes through the common synthetic account protocol.</summary>
internal sealed class MerchantBrowserSessions(MerchantStartupProbeFactory factory) : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (context, pipeline) =>
        {
            var request = context.Request;
            if (request.Path != "/api/test-fixture/merchant-session")
            {
                await pipeline(context);
                return;
            }

            if (!MerchantAccountBrowser.Authorized(context) || !HttpMethods.IsPost(request.Method))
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
        });
        next(app);
    };

    private sealed record FixtureActor(string Email);
}
