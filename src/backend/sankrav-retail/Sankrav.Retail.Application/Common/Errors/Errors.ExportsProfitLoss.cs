using ErrorOr;

namespace Sankrav.Retail.Application.Common.Errors;

public static partial class Errors
{
    public static class ExportsProfitLoss
    {
        public static Error InvalidFormat =>
            Error.Validation("Exports.ProfitLoss.InvalidFormat", "'format' must be xlsx.");

        public static Error InvalidType =>
            Error.Validation(
                "Exports.ProfitLoss.InvalidType",
                "'type' must be one of: all, sale, saleReturn, saleCancellation, inventoryAdjustment.");

        public static Error InvalidDateRange =>
            Error.Validation("Exports.ProfitLoss.InvalidDateRange", "'from' date must be before or equal to 'to' date.");

        public static Error DateRangeTooLong =>
            Error.Validation("Exports.ProfitLoss.DateRangeTooLong", "The date range cannot exceed 90 days.");
    }
}
