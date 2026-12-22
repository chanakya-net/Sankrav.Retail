using FluentValidation.TestHelper;
using Sankrav.Retail.Application.Features.Users.Commands.UpdateMyProfile;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Users.Validators;

public class UpdateMyProfileCommandValidatorTests
{
    private readonly UpdateMyProfileCommandValidator _v = new();

    private static UpdateMyProfileCommand Valid() =>
        new(Guid.NewGuid(), "en-IN");

    [Fact]
    public void Validate_WhenLanguageUnsupported_ReturnsError() =>
        _v.TestValidate(Valid() with { Language = "fr-FR" }).ShouldHaveValidationErrorFor(x => x.Language);

    [Fact]
    public void Validate_WhenValid_NoErrors() =>
        _v.TestValidate(Valid()).ShouldNotHaveAnyValidationErrors();
}
