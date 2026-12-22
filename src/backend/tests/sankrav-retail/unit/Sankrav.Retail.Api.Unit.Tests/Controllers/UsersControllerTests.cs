using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ErrorOr;
using Sankrav.Retail.Api.Controllers;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Auth.DTOs;
using Sankrav.Retail.Application.Features.Users.Commands.UpdateMyProfile;
using Sankrav.Retail.Application.Features.Users.DTOs;
using Sankrav.Retail.Application.Features.Users.Queries.GetShopUsers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Wolverine;

namespace Sankrav.Retail.Api.Unit.Tests.Controllers;

public class UsersControllerTests
{
    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();
    private readonly UsersController _controller;

    public UsersControllerTests()
    {
        _controller = new UsersController(_bus);
    }

    [Fact]
    public async Task UpdateMyProfile_WhenUserMissing_ReturnsUnauthorized()
    {
        SetUserClaims();

        var result = await _controller.UpdateMyProfile(
            new UpdateMyProfileRequest("hi-IN"),
            CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task UpdateMyProfile_WhenSuccessful_ReturnsOkAndDispatchesCommand()
    {
        var userId = Guid.NewGuid();
        SetUserClaims(new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()));

        var request = new UpdateMyProfileRequest("hi-IN");
        var profile = CreateProfile(userId);
        ArrangeBusResponse<UserDto>(profile);

        var result = await _controller.UpdateMyProfile(request, CancellationToken.None);

        // The saved profile comes back on its own: saving a language is not a credential event, so the
        // response carries no token for the client to adopt.
        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(profile, ok.Value);

        await _bus.Received(1).InvokeAsync<ErrorOr<UserDto>>(
            Arg.Is<UpdateMyProfileCommand>(c =>
                c.UserId == userId
                && c.Language == request.Language),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateMyProfile_WhenSubMissingButNameIdentifierPresent_UsesNameIdentifierAsUserId()
    {
        var userId = Guid.NewGuid();
        SetUserClaims(new Claim(ClaimTypes.NameIdentifier, userId.ToString()));

        var request = new UpdateMyProfileRequest("hi-IN");
        var profile = CreateProfile(userId);
        ArrangeBusResponse<UserDto>(profile);

        var result = await _controller.UpdateMyProfile(request, CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(profile, ok.Value);

        await _bus.Received(1).InvokeAsync<ErrorOr<UserDto>>(
            Arg.Is<UpdateMyProfileCommand>(c => c.UserId == userId),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetShopUsers_WhenNoActiveShopClaim_ReturnsBadRequest()
    {
        var userId = Guid.NewGuid();
        SetUserClaims(new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()));

        var result = await _controller.GetShopUsers(CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status400BadRequest, objectResult.StatusCode);
    }

    [Fact]
    public async Task GetShopUsers_WhenSuccessful_ReturnsOkAndDispatchesQuery()
    {
        var userId = Guid.NewGuid();
        var shopId = Guid.NewGuid();
        SetUserClaims(
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim("active_shop_id", shopId.ToString()));

        IReadOnlyList<ShopUserDto> users = [
            new(Guid.NewGuid(), "Owner", "User", "owner@test.com", "+15551231234", "Owner", "Active", 0, []),
            new(Guid.NewGuid(), "Sales", "User", null, "+15557654321", "Staff", "Active", 0, [])
        ];
        ArrangeBusResponse<IReadOnlyList<ShopUserDto>>(users.ToList());

        var result = await _controller.GetShopUsers(CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(users, ok.Value);

        await _bus.Received(1).InvokeAsync<ErrorOr<IReadOnlyList<ShopUserDto>>>(
            Arg.Is<GetShopUsersQuery>(q => q.UserId == userId && q.ShopId == shopId),
            Arg.Any<CancellationToken>());
    }

    private void ArrangeBusResponse<T>(ErrorOr<T> response)
    {
        _bus.InvokeAsync<ErrorOr<T>>(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(response));
    }

    private void SetUserClaims(params Claim[] claims)
    {
        var identity = claims.Length == 0 ? new ClaimsIdentity() : new ClaimsIdentity(claims, "test");
        _controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identity)
            }
        };
    }

    private static UserDto CreateProfile(Guid userId) =>
        new(userId, "updated@test.com", "+15551234567", "Updated", "User");

}
