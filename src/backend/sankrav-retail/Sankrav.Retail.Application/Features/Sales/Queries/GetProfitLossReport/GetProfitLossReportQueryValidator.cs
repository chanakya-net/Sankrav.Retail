using FluentValidation;
using Sankrav.Retail.Application.Common.Errors;

namespace Sankrav.Retail.Application.Features.Sales.Queries.GetProfitLossReport;

internal sealed class GetProfitLossReportQueryValidator : AbstractValidator<GetProfitLossReportQuery>
{
    public GetProfitLossReportQueryValidator()
    {
        RuleFor(x => x)
            .Must(HaveValidDateRange)
            .WithErrorCode(Errors.SalesProfitLoss.InvalidDateRange.Code)
            .WithMessage(Errors.SalesProfitLoss.InvalidDateRange.Description);

        RuleFor(x => x.Type)
            .Must(ProfitLossTypeFilter.IsAllowed)
            .WithErrorCode(Errors.SalesProfitLoss.InvalidType.Code)
            .WithMessage(Errors.SalesProfitLoss.InvalidType.Description);
    }

    private static bool HaveValidDateRange(GetProfitLossReportQuery query) =>
        !query.From.HasValue
        || !query.To.HasValue
        || ProfitLossDateRange.IsOrdered(query.From.Value, query.To.Value);
}
