using ErrorOr;

namespace Sankrav.Retail.Application.Common.Errors;

public static partial class Errors
{
    public static class SalesProfitLoss
    {
        public static Error InvalidDateRange =>
            Error.Validation("Sales.ProfitLoss.InvalidDateRange", "'from' date must be before or equal to 'to' date.");

        public static Error DateRangeTooLong =>
            Error.Validation("Sales.ProfitLoss.DateRangeTooLong", "The date range cannot exceed 90 days.");

        public static Error InvalidType =>
            Error.Validation(
                "Sales.ProfitLoss.InvalidType",
                "'type' must be one of: all, sale, saleReturn, saleCancellation, inventoryAdjustment.");
    }
}
