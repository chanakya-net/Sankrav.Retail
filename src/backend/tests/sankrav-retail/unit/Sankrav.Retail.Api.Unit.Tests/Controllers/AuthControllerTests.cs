using ErrorOr;
using Sankrav.Retail.Api.Controllers;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Auth.DTOs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Wolverine;

namespace Sankrav.Retail.Api.Unit.Tests.Controllers;

public class AuthControllerTests
{
    private readonly IMessageBus _bus = Substitute.For<IMessageBus>();
    private readonly AuthController _controller;

    public AuthControllerTests()
    {
        _controller = new AuthController(_bus);
    }

    [Fact]
    public async Task RefreshToken_WhenSuccessful_ReturnsOk()
    {
        var authResult = CreateAuthResult();
        ArrangeBusResponse<AuthResult>(authResult);

        var result = await _controller.RefreshToken(
            new RefreshTokenRequest("refresh-token"),
            CancellationToken.None);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(authResult, ok.Value);
    }

    [Fact]
    public async Task RefreshToken_WhenUnauthorizedError_ReturnsUnauthorized()
    {
        ArrangeBusResponse<AuthResult>(Errors.Auth.InvalidRefreshToken);

        var result = await _controller.RefreshToken(
            new RefreshTokenRequest("refresh-token"),
            CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, objectResult.StatusCode);
    }

    [Fact]
    public async Task RefreshToken_WhenUnexpectedError_ReturnsInternalServerError()
    {
        ArrangeBusResponse<AuthResult>(Error.Unexpected("Auth.Unexpected", "Unexpected failure"));

        var result = await _controller.RefreshToken(
            new RefreshTokenRequest("refresh-token"),
            CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status500InternalServerError, objectResult.StatusCode);
    }

    [Fact]
    public async Task RevokeToken_WhenSuccessful_ReturnsNoContent()
    {
        ArrangeBusResponse<bool>(true);

        var result = await _controller.RevokeToken(
            new RevokeTokenRequest("refresh-token"),
            CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public async Task RevokeToken_WhenNotFoundError_ReturnsNotFound()
    {
        ArrangeBusResponse<bool>(Error.NotFound("Auth.RefreshTokenNotFound", "Token not found"));

        var result = await _controller.RevokeToken(
            new RevokeTokenRequest("refresh-token"),
            CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status404NotFound, objectResult.StatusCode);
    }

    [Fact]
    public async Task RevokeToken_WhenUnauthorizedError_ReturnsUnauthorized()
    {
        ArrangeBusResponse<bool>(Errors.Auth.InvalidRefreshToken);

        var result = await _controller.RevokeToken(
            new RevokeTokenRequest("refresh-token"),
            CancellationToken.None);

        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status401Unauthorized, objectResult.StatusCode);
    }

    private void ArrangeBusResponse<T>(ErrorOr<T> response)
    {
        _bus.InvokeAsync<ErrorOr<T>>(Arg.Any<object>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(response));
    }

    private static AuthResult CreateAuthResult()
    {
        return new AuthResult(
            "access-token",
            "refresh-token",
            DateTimeOffset.UtcNow.AddMinutes(15),
            DateTimeOffset.UtcNow.AddDays(7),
            new UserDto(Guid.NewGuid(), "user@test.com", null, "First", "Last"));
    }


}
