using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Api.Middleware.RateLimiting;
using Sankrav.Retail.Application.Features.Auth.DTOs;
using Sankrav.Retail.Application.Features.Users.Commands.ChangeMyPassword;
using Sankrav.Retail.Application.Features.Users.Commands.UpdateMyProfile;
using Sankrav.Retail.Application.Features.Users.DTOs;
using Sankrav.Retail.Application.Features.Users.Queries.GetShopUsers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Sankrav.Retail.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public sealed class UsersController : AuthenticatedControllerBase
{
    public UsersController(IMessageBus bus) : base(bus)
    {
    }

    [HttpGet]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> GetShopUsers(CancellationToken cancellationToken)
    {
        var auth = CheckAuthAndShop();
        if (auth is not null)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr.ErrorOr<IReadOnlyList<ShopUserDto>>>(
            new GetShopUsersQuery(UserId!.Value, ActiveShopId!.Value),
            cancellationToken);

        return result.ToActionResult(Ok);
    }

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPut("me")]
    [LicenceAction(LicenceAction.Authentication)]
    public async Task<IActionResult> UpdateMyProfile([FromBody] UpdateMyProfileRequest request, CancellationToken cancellationToken)
    {
        var auth = CheckAuth();
        if (auth is not null)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr.ErrorOr<UserDto>>(
            new UpdateMyProfileCommand(
                UserId!.Value,
                request.Email,
                request.PhoneNumber,
                request.FirstName,
                request.LastName,
                request.Language,
                SecurityVersion),
            cancellationToken);

        return result.ToActionResult(Ok);
    }
#pragma warning restore CA1062

    // Checks the current password, so it is a guessing route for anyone holding a session: the
    // same budget as reauthentication, counted against the signed-in account.
#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost("me/change-password")]
    [RateLimit(Limit = 5, PeriodInMinutes = 15, BackoffMinutes = 15, Subject = RateLimitSubject.Account, FailClosed = true)]
    [LicenceAction(LicenceAction.Authentication)]
    public async Task<IActionResult> ChangeMyPassword([FromBody] ChangeMyPasswordRequest request, CancellationToken cancellationToken)
    {
        var auth = CheckAuth();
        if (auth is not null)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr.ErrorOr<bool>>(
            new ChangeMyPasswordCommand(UserId!.Value, request.CurrentPassword, request.NewPassword),
            cancellationToken);

        return result.ToActionResult(_ => Ok(new { message = "Password changed successfully." }));
    }
#pragma warning restore CA1062
}

public sealed record UpdateMyProfileRequest(
    string? Email,
    string? PhoneNumber,
    string FirstName,
    string LastName,
    string Language = "en-IN");
public sealed record ChangeMyPasswordRequest(string CurrentPassword, string NewPassword);
