using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Features.Auth.DTOs;

namespace Sankrav.Retail.Application.Features.Auth.Commands.RefreshToken;

public sealed class RefreshTokenCommandHandler(IAuthSessionService sessions)
{
#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.Authentication)]
    public Task<ErrorOr<AuthResult>> HandleAsync(
        RefreshTokenCommand command,
        CancellationToken cancellationToken) =>
        sessions.RotateAsync(command.RefreshToken, command.PreferredShopId, cancellationToken);
#pragma warning restore CA1062
}
