using ErrorOr;
using Sankrav.Retail.Application.Features.Sales.DTOs;

namespace Sankrav.Retail.Application.Common.Errors;

public static partial class Errors
{
    public static class SalesHistory
    {
        public static Error InvalidDateRange =>
            Error.Validation("Sales.History.InvalidDateRange", "'from' date must be before or equal to 'to' date.");

        public static Error InvalidStatus =>
            Error.Validation(
                "Sales.History.InvalidStatus",
                $"'status' must be one of: all, {SaleHistoryStatus.Paid}, {SaleHistoryStatus.PartiallyPaid}, "
                + $"{SaleHistoryStatus.Refunded}, {SaleHistoryStatus.Unknown}, {SaleHistoryStatus.Cancelled}.");
    }
}
