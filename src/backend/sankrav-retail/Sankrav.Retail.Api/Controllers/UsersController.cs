using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Api.Middleware.RateLimiting;
using Sankrav.Retail.Application.Features.Auth.DTOs;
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
        if (CheckAuthAndShop() is { } auth)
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
        if (CheckAuth() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr.ErrorOr<UserDto>>(
            new UpdateMyProfileCommand(
                UserId!.Value,
                request.Language,
                SecurityVersion),
            cancellationToken);

        return result.ToActionResult(Ok);
    }
#pragma warning restore CA1062

}

public sealed record UpdateMyProfileRequest(
    string Language = "en-IN");
