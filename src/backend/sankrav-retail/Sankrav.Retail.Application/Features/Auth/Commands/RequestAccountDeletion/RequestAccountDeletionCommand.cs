using FluentValidation;
using Sankrav.Retail.Application.Common.Security;

namespace Sankrav.Retail.Application.Features.Auth.Commands.RequestAccountDeletion;

public sealed record RequestAccountDeletionCommand(SessionClaims Session, bool Confirmed);

internal sealed class RequestAccountDeletionCommandValidator : AbstractValidator<RequestAccountDeletionCommand>
{
    public RequestAccountDeletionCommandValidator()
    {
        RuleFor(request => request.Confirmed).Equal(true);
    }
}
