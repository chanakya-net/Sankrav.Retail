using FluentValidation;

namespace Sankrav.Retail.Application.Features.Sales.Queries.GetProfitLossReport;

internal sealed class GetProfitLossReportQueryValidator : AbstractValidator<GetProfitLossReportQuery>
{
    public GetProfitLossReportQueryValidator()
    {
        RuleFor(x => x)
            .Must(HaveValidDateRange)
            .WithErrorCode("Sales.ProfitLoss.InvalidDateRange")
            .WithMessage("'from' date must be before or equal to 'to' date.");

        RuleFor(x => x.Type)
            .Must(ProfitLossTypeFilter.IsAllowed)
            .WithErrorCode("Sales.ProfitLoss.InvalidType")
            .WithMessage("'type' must be one of: all, sale, saleReturn, saleCancellation, inventoryAdjustment.");
    }

    private static bool HaveValidDateRange(GetProfitLossReportQuery query) =>
        !query.From.HasValue
        || !query.To.HasValue
        || query.From.Value <= query.To.Value;
}
