using FluentValidation;

namespace Sankrav.Retail.Application.Features.Users.Commands.UpdateMyProfile;

internal sealed class UpdateMyProfileCommandValidator : AbstractValidator<UpdateMyProfileCommand>
{
    private static readonly string[] SupportedLanguages = ["en-IN", "hi-IN", "ta-IN", "te-IN", "bn-IN", "ml-IN"];

    public UpdateMyProfileCommandValidator()
    {
        RuleFor(x => x.Language)
            .NotEmpty()
            .Must(language => SupportedLanguages.Contains(language))
            .WithMessage("Language must be one of the supported locale codes.");
    }
}
