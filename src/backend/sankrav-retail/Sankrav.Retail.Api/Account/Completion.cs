using Sankrav.Retail.Application.Features.Auth.Account;
using Microsoft.Extensions.Options;
using Sankrav.Retail.Infrastructure.Account;
using Sankrav.Identity.AspNetCore;
using Sankrav.Identity.Client;
using Sankrav.Identity.Contracts;

namespace Sankrav.Retail.Api.Account;

internal sealed class Completion(
    AccountCheck check, Admission admission, AppAttempts apps, AppCorrelation correlation,
    IInvitationClient invitations, IOptions<IdentityClientOptions> options)
    : IIdentityCompletion, IIdentityInvitationCompletion, IIdentityFailureCompletion
{
    public async Task<IResult> CompleteAsync(HttpContext context, IdentityResult verified, string returnPage, CancellationToken ct)
    {
        var result = await check.CheckAsync(verified, ct);
        return await FinishAsync(context, returnPage, result, ct);
    }

    public Task<IResult> CompleteFailureAsync(HttpContext context, string returnPage, string errorCode, CancellationToken ct)
    {
        var refusal = errorCode switch
        {
            "contact_required" => new Outcome("email-needed"),
            "mfa_enrollment" => Outcome.SecondFactor,
            "unavailable" => Outcome.Unavailable,
            _ => Outcome.Restart,
        };
        return FinishAsync(context, returnPage, new CheckedAccount(null, refusal), ct);
    }

    private async Task<IResult> FinishAsync(HttpContext context, string returnPage, CheckedAccount result, CancellationToken ct)
    {
        if (returnPage == "/app-return")
        {
            var handle = context.Request.Cookies[AppAttempts.Cookie];
            context.Response.Cookies.Delete(AppAttempts.Cookie, CookieOptions());
            return Reply(context, await apps.StageAsync(handle, correlation.Completed, result, ct));
        }

        if (result.Refusal is not null)
        {
            return Reply(context, result.Refusal);
        }

        // These hints confer no authority. Admission checks the account, live membership and proof under lock.
        var headers = context.Request.Headers;
        JoinedShop? joined = null;
        if (returnPage == "/login" && (headers.ContainsKey("X-Retail-Joined-User") || headers.ContainsKey("X-Retail-Joined-Shop")))
        {
            if (!Guid.TryParseExact(headers["X-Retail-Joined-User"], "D", out var user)
                || !Guid.TryParseExact(headers["X-Retail-Joined-Shop"], "D", out var shop))
            {
                return Reply(context, Outcome.Denied);
            }

            joined = new JoinedShop(user, shop);
        }

        var firstShop = returnPage == "/login" && headers["X-Retail-Entry"] == "first-shop";
        var target = new Destination(returnPage, GuideFirstShop: firstShop, Joined: joined);
        return Reply(context, await admission.AdmitAsync(result.Proof!, target, ct));
    }

    public async Task<IResult> CompleteInvitationAsync(
        HttpContext context, IdentityResult verified, InvitationHandoff handoff, CancellationToken ct)
    {
        // Resolve spends the one-time invitation handoff. Check for outstanding revocations first.
        var result = await check.CheckAsync(verified, ct, joining: true);
        if (result.Refusal is not null)
        {
            return Reply(context, result.Refusal);
        }

        try
        {
            var request = new ResolveInvitation(handoff, verified.Sub, verified.Sid, verified.SecurityRevision);
            var evidence = await invitations.ResolveAsync(request, ct);
            if (evidence.Invitation != handoff.Invitation)
            {
                return Reply(context, Outcome.Denied);
            }

            var target = new Destination("/join", Invite: evidence);
            return Reply(context, await admission.AdmitAsync(result.Proof!, target, ct));
        }
        catch (IdentityClientException ex) when (ex.StatusCode is 400 or 403 or 404 or 409 or 410)
        {
            return Reply(context, Outcome.Denied);
        }
        catch (Exception ex) when (ProviderCall.Transient(ex) && !ct.IsCancellationRequested)
        {
            return Reply(context, Outcome.Unavailable);
        }
    }

    internal static CookieOptions CookieOptions() => new()
    {
        Secure = true,
        HttpOnly = true,
        SameSite = SameSiteMode.Lax,
        Path = "/",
    };

    internal IResult Reply(HttpContext context, Outcome result)
    {
        AccountMetrics.Outcomes.Add(1, new KeyValuePair<string, object?>("outcome", result.OutcomeName));
        if (result.Session is not null && context.RequestServices.GetService<AssignedAccount>() is { } assigned)
        {
            assigned.SignedIn(context.RequestServices.GetRequiredService<IdentityRuntimeConnection>());
        }

        if (result.OutcomeName == "unavailable")
        {
            context.Response.Headers.RetryAfter = "5";
        }

        return Results.Ok(new
        {
            outcome = result.OutcomeName,
            result.Session,
            result.UserId,
            result.ShopId,
            result.ReturnPage,
            result.ReturnUrl,
            reference = context.TraceIdentifier,
            accountPortal = options.Value.Issuer,
        });
    }
}
