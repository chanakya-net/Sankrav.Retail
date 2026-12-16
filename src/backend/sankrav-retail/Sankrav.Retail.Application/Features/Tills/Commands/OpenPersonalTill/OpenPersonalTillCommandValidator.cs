using FluentValidation;
using Sankrav.Retail.Domain.ValueObjects;

namespace Sankrav.Retail.Application.Features.Tills.Commands.OpenPersonalTill;

public sealed class OpenPersonalTillCommandValidator : AbstractValidator<OpenPersonalTillCommand>
{
    public OpenPersonalTillCommandValidator()
    {
        RuleFor(x => x.ShopId).NotEmpty();
        RuleFor(x => x.ActorUserId).NotEmpty();
        RuleFor(x => x.OperationKey).NotEmpty().Must(x => x is not null && x.Trim().Length <= 128);
        RuleFor(x => x.Name).NotEmpty().Must(x => x is not null && x.Trim().Length <= 100);
        RuleFor(x => x.OpeningFloat).Must(x => TillMoney.IsValid(x) && x >= 0);
    }
}
