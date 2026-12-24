using FluentValidation;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Sales.Queries.GetProfitLossReport;

namespace Sankrav.Retail.Application.Features.Exports.ProfitLoss.Queries.ExportProfitLoss;

public sealed class ExportProfitLossQueryValidator : AbstractValidator<ExportProfitLossQuery>
{
    public ExportProfitLossQueryValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.ShopId)
            .NotEmpty();

        RuleFor(x => x.Format)
            .Must(BeSupportedFormat)
            .WithErrorCode(Errors.ExportsProfitLoss.InvalidFormat.Code)
            .WithMessage(Errors.ExportsProfitLoss.InvalidFormat.Description);

        RuleFor(x => x.Type)
            .Must(ProfitLossTypeFilter.IsAllowed)
            .WithErrorCode(Errors.ExportsProfitLoss.InvalidType.Code)
            .WithMessage(Errors.ExportsProfitLoss.InvalidType.Description);

        RuleFor(x => x)
            .Must(HaveValidDateRange)
            .WithErrorCode(Errors.ExportsProfitLoss.InvalidDateRange.Code)
            .WithMessage(Errors.ExportsProfitLoss.InvalidDateRange.Description);
    }

    private static bool BeSupportedFormat(string? format) =>
        string.Equals(format, "xlsx", StringComparison.OrdinalIgnoreCase);

    private static bool HaveValidDateRange(ExportProfitLossQuery query) =>
        query.From is not { } from || query.To is not { } to || ProfitLossDateRange.IsOrdered(from, to);
}
