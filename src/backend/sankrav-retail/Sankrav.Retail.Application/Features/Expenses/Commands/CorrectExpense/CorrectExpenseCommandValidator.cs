using Sankrav.Retail.Domain.Entities;
using FluentValidation;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Application.Common.Errors;

namespace Sankrav.Retail.Application.Features.Expenses.Commands.CorrectExpense;

internal sealed class CorrectExpenseCommandValidator : AbstractValidator<CorrectExpenseCommand>
{
    public CorrectExpenseCommandValidator()
    {
        RuleFor(x => x.OperationKey)
            .Must(key => key is null || key.Trim().Length is >= 1 and <= OperationReceipt.MaxKeyLength)
            .WithErrorCode(Errors.Operation.InvalidKey.Code);

        RuleFor(x => x.Treatment).Must(t => !t.HasValue || Enum.IsDefined(t.Value))
            .WithErrorCode(Errors.Expense.InvalidTreatment.Code)
            .WithMessage(Errors.Expense.InvalidTreatment.Description);

        RuleFor(x => x.CategoryName)
            .NotEmpty().WithErrorCode(Errors.Expense.CategoryNameRequired.Code)
            .MaximumLength(100);

        RuleFor(x => x.PaidTo)
            .NotEmpty().WithErrorCode(Errors.Expense.PaidToRequired.Code)
            .MaximumLength(255);

        RuleFor(x => x.Amount)
            .GreaterThan(0).WithErrorCode(Errors.Expense.AmountMustBePositive.Code);

        RuleFor(x => x.Description)
            .MaximumLength(500)
            .When(x => !string.IsNullOrWhiteSpace(x.Description));
    }
}
