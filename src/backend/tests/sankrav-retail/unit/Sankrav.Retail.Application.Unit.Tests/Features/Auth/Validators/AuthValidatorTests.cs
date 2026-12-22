using FluentValidation.TestHelper;
using Sankrav.Retail.Application.Features.Auth.Commands.RefreshToken;
using Sankrav.Retail.Application.Features.Auth.Commands.RevokeToken;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Auth.Validators;

public class RefreshTokenCommandValidatorTests
{
    private readonly RefreshTokenCommandValidator _v = new();

    [Fact]
    public void Validate_WhenRefreshTokenEmpty_ReturnsError() =>
        _v.TestValidate(new RefreshTokenCommand("")).ShouldHaveValidationErrorFor(x => x.RefreshToken);

    [Fact]
    public void Validate_WhenValid_NoErrors() =>
        _v.TestValidate(new RefreshTokenCommand("token-value")).ShouldNotHaveAnyValidationErrors();
}

public class RevokeTokenCommandValidatorTests
{
    private readonly RevokeTokenCommandValidator _v = new();

    [Fact]
    public void Validate_WhenRefreshTokenEmpty_ReturnsError() =>
        _v.TestValidate(new RevokeTokenCommand("")).ShouldHaveValidationErrorFor(x => x.RefreshToken);

    [Fact]
    public void Validate_WhenValid_NoErrors() =>
        _v.TestValidate(new RevokeTokenCommand("token-value")).ShouldNotHaveAnyValidationErrors();
}
