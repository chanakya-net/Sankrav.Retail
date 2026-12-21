using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Api.Middleware.RateLimiting;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Auth.Commands.RefreshToken;
using Sankrav.Retail.Application.Features.Auth.Commands.RevokeToken;
using Sankrav.Retail.Application.Features.Auth.DTOs;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Sankrav.Retail.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IMessageBus bus) : ControllerBase
{
    // ── Token management ──────────────────────────────────────────────────────

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost("token/refresh")]
    [LicenceAction(LicenceAction.Authentication)]
    public async Task<IActionResult> RefreshToken(
        [FromBody] RefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        var result = await bus.InvokeAsync<ErrorOr.ErrorOr<AuthResult>>(
            new RefreshTokenCommand(request.RefreshToken, request.ActiveShopId),
            cancellationToken);

        return result.ToActionResult(auth => Ok(auth));
    }
#pragma warning restore CA1062

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost("token/revoke")]
    [LicenceAction(LicenceAction.Authentication)]
    public async Task<IActionResult> RevokeToken(
        [FromBody] RevokeTokenRequest request,
        CancellationToken cancellationToken)
    {
        var hash = request.RefreshToken is { Length: > 0 and <= 256 } token
            ? Application.Common.Security.RefreshTokenSecrets.Hash(token)
            : null;
        if (hash == null && request.RefreshTokenHash is { Length: 43 } digest
            && System.Buffers.Text.Base64Url.IsValid(digest))
        {
            var hex = Convert.ToHexString(System.Buffers.Text.Base64Url.DecodeFromChars(digest));
            hash = Application.Common.Security.RefreshTokenSecrets.LookupHash(hex);
        }

        if (hash == null)
        {
            return Errors.Auth.InvalidRefreshToken.ToProblemResult();
        }

        var result = await bus.InvokeAsync<ErrorOr.ErrorOr<bool>>(
            new RevokeTokenCommand(hash, request.ReplacedBySessionId),
            cancellationToken);

        return result.ToActionResult(_ => NoContent());
    }
#pragma warning restore CA1062
}

// ── Request models ─────────────────────────────────────────────────────────────

// The refresh secret is left out of the string form: MVC logs action arguments that way at Trace,
// and a raised log level must not be enough to write live credentials to the log store.
public sealed record RefreshTokenRequest(string RefreshToken, Guid? ActiveShopId = null)
{
    public override string ToString() => $"{nameof(RefreshTokenRequest)} {{ ActiveShopId = {ActiveShopId} }}";
}

public sealed record RevokeTokenRequest(
    string? RefreshToken = null,
    string? RefreshTokenHash = null,
    Guid? ReplacedBySessionId = null)
{
    public override string ToString() => nameof(RevokeTokenRequest);
}
