using FluentValidation;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Expenses.Queries.GetExpenses;

public sealed class GetExpensesQueryValidator : AbstractValidator<GetExpensesQuery>
{
    public GetExpensesQueryValidator()
    {
        RuleFor(q => q.Status)
            .Must(status => string.IsNullOrWhiteSpace(status) ||
                status.Trim().Equals("all", StringComparison.OrdinalIgnoreCase) ||
                status.Trim().Equals("active", StringComparison.OrdinalIgnoreCase) ||
                status.Trim().Equals("voided", StringComparison.OrdinalIgnoreCase))
            .WithErrorCode(Errors.Expense.InvalidStatus.Code)
            .WithMessage(Errors.Expense.InvalidStatus.Description);
        RuleFor(q => q.PageNumber)
            .Must((query, page) => page >= 1 && ((long)page - 1) * query.PageSize <= int.MaxValue)
            .WithErrorCode(Errors.Expense.InvalidPageNumber.Code)
            .WithMessage(Errors.Expense.InvalidPageNumber.Description);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100)
            .WithErrorCode(Errors.Expense.InvalidPageSize.Code)
            .WithMessage(Errors.Expense.InvalidPageSize.Description);
    }

    public static ExpenseStatusFilter ParseStatus(string? status) => status?.Trim().ToLowerInvariant() switch
    {
        "active" => ExpenseStatusFilter.Active,
        "voided" => ExpenseStatusFilter.Voided,
        _ => ExpenseStatusFilter.All,
    };
}
