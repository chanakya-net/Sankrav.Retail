using Sankrav.Retail.Application.Features.Auth.Account;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Sankrav.Retail.Api.Account;
using Sankrav.Retail.Api.Middleware.RateLimiting;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Infrastructure.Account;
using Sankrav.Identity.Client;

namespace Sankrav.Retail.Api.Controllers;

public sealed record BindApp(string Attempt)
{
    public override string ToString() => nameof(BindApp);
}

[ApiController]
[Route("api/identity")]
public sealed class AccountController(IAntiforgery csrf, IOptions<IdentityClientOptions> options, TimeProvider clock) : ControllerBase
{
    private AppAttempts Apps => HttpContext.RequestServices.GetRequiredService<AppAttempts>();

    [HttpGet("bootstrap"), LicenceAction(LicenceAction.Authentication), RateLimit(Limit = 60, PeriodInMinutes = 5, FailClosed = true)]
    public IActionResult Bootstrap() =>
        Ok(new { csrf = csrf.GetAndStoreTokens(HttpContext).RequestToken, accountPortal = options.Value.Issuer });

    [HttpPost("app/start"), LicenceAction(LicenceAction.Authentication), RateLimit(Limit = 30, PeriodInMinutes = 5, FailClosed = true)]
    public async Task<IActionResult> Start([FromBody] AppStart request, CancellationToken ct) =>
        await Apps.StartAsync(request, ct) is { } result ? Ok(result) : BadRequest();

    [HttpPost("app/bind"), LicenceAction(LicenceAction.Authentication), RateLimit(Limit = 30, PeriodInMinutes = 5, FailClosed = true)]
    public async Task<IActionResult> Bind([FromBody] BindApp request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await csrf.IsRequestValidAsync(HttpContext))
        {
            return StatusCode(403);
        }

        if (await Apps.BindAsync(request.Attempt, ct) is not { } binding)
        {
            return BadRequest();
        }

        var cookie = Completion.CookieOptions();
        cookie.MaxAge = binding.Expires - clock.GetUtcNow();
        Response.Cookies.Append(AppAttempts.Cookie, request.Attempt, cookie);
        return Ok(new { binding.ForceFresh, binding.SharedDevice, binding.RequireMfa });
    }

    [HttpPost("app/complete"), LicenceAction(LicenceAction.Authentication), RateLimit(Limit = 30, PeriodInMinutes = 5, FailClosed = true)]
    public async Task<IResult> Complete([FromBody] AppFinish request, CancellationToken ct)
    {
        var services = HttpContext.RequestServices;
        var result = await Apps.FinishAsync(
            request, services.GetRequiredService<Admission>(), services.GetRequiredService<AccountCheck>(), ct);
        return services.GetRequiredService<Completion>().Reply(HttpContext, result);
    }
}
