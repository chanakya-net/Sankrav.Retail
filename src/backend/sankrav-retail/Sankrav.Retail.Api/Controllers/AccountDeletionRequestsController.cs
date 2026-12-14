using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Api.Middleware.RateLimiting;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.Auth.Commands.RequestAccountDeletion;
using Wolverine;

namespace Sankrav.Retail.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/auth/account-deletion-requests")]
public sealed class AccountDeletionRequestsController(IMessageBus bus) : ControllerBase
{
    [HttpPost]
    [RateLimit(Limit = 5, PeriodInMinutes = 15, BackoffMinutes = 15, Subject = RateLimitSubject.Account, FailClosed = true)]
    [LicenceAction(LicenceAction.Authentication)]
    public async Task<IActionResult> RequestDeletion([FromBody] AccountDeletionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var session = SessionClaims.TryRead(User);
        if (session is null)
        {
            return Unauthorized();
        }

        var result = await bus.InvokeAsync<ErrorOr.ErrorOr<bool>>(
            new RequestAccountDeletionCommand(session, request.Confirmed),
            cancellationToken);

        return result.ToActionResult(_ => Accepted());
    }
}

public sealed record AccountDeletionRequest(bool Confirmed);
