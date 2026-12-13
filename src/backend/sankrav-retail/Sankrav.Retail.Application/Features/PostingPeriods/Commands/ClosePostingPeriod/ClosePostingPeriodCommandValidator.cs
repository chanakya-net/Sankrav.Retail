using FluentValidation;
using Sankrav.Retail.Application.Features.PostingPeriods.Services;

namespace Sankrav.Retail.Application.Features.PostingPeriods.Commands.ClosePostingPeriod;

internal sealed class ClosePostingPeriodCommandValidator : AbstractValidator<ClosePostingPeriodCommand>
{
    public ClosePostingPeriodCommandValidator()
    {
        RuleFor(x => x.PeriodStart).MustStartAMonth();
        RuleFor(x => x.Reason).MustBeAReason();
        RuleFor(x => x.OperationKey).MustBeAnOperationKey();
    }
}
