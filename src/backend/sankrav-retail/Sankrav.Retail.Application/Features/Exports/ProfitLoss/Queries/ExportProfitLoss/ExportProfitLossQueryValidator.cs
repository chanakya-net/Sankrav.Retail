using FluentValidation;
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
            .WithErrorCode("Exports.ProfitLoss.InvalidFormat")
            .WithMessage("'format' must be xlsx.");

        RuleFor(x => x.Type)
            .Must(ProfitLossTypeFilter.IsAllowed)
            .WithErrorCode("Exports.ProfitLoss.InvalidType")
            .WithMessage("'type' must be one of: all, sale, saleReturn, saleCancellation, inventoryAdjustment.");

        RuleFor(x => x)
            .Must(HaveValidDateRange)
            .WithErrorCode(ProfitLossExportRange.ErrorCode)
            .WithMessage(ProfitLossExportRange.Message);
    }

    private static bool BeSupportedFormat(string? format) =>
        string.Equals(format, "xlsx", StringComparison.OrdinalIgnoreCase);

    private static bool HaveValidDateRange(ExportProfitLossQuery query) =>
        query.From is not { } from || query.To is not { } to || ProfitLossExportRange.IsValid(from, to);
}
