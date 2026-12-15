using FluentValidation;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Sales.DTOs;

namespace Sankrav.Retail.Application.Features.Sales.Queries.GetSales;

internal sealed class GetSalesQueryValidator : AbstractValidator<GetSalesQuery>
{
    public GetSalesQueryValidator()
    {
        RuleFor(x => x)
            .Must(HaveValidDateRange)
            .WithErrorCode(Errors.SalesHistory.InvalidDateRange.Code)
            .WithMessage(Errors.SalesHistory.InvalidDateRange.Description);

        RuleFor(x => x.Status)
            .Must(status => SaleHistoryStatus.IsValid(status))
            .WithErrorCode(Errors.SalesHistory.InvalidStatus.Code)
            .WithMessage(Errors.SalesHistory.InvalidStatus.Description);
    }

    private static bool HaveValidDateRange(GetSalesQuery query) =>
        !query.From.HasValue
        || !query.To.HasValue
        || query.From.Value <= query.To.Value;
}
