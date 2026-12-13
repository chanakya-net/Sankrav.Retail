using FluentValidation;
using Sankrav.Retail.Application.Features.PostingPeriods.Services;

namespace Sankrav.Retail.Application.Features.PostingPeriods.Commands.ReopenPostingPeriod;

internal sealed class ReopenPostingPeriodCommandValidator : AbstractValidator<ReopenPostingPeriodCommand>
{
    public ReopenPostingPeriodCommandValidator()
    {
        RuleFor(x => x.PeriodStart).MustStartAMonth();
        RuleFor(x => x.Reason).MustBeAReason();
        RuleFor(x => x.OperationKey).MustBeAnOperationKey();
    }
}
