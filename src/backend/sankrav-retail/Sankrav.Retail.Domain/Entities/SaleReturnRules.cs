using ErrorOr;
using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.ValueObjects;

namespace Sankrav.Retail.Domain.Entities;

internal static class SaleReturnRules
{
    internal static ErrorOr<Success> ValidateLineNotes(IReadOnlyList<SaleReturnLineInput> lines)
    {
        foreach (var line in lines)
        {
            if (!string.IsNullOrWhiteSpace(line.Notes))
            {
                continue;
            }

            if (line.Condition == SaleReturnCondition.Wastage)
            {
                return Errors.Sale.ReturnNoteRequired("wastage returns");
            }

            if (line.ApprovedRefundAmount == 0m)
            {
                return Errors.Sale.ReturnNoteRequired("zero refunds");
            }

            if (line.ApprovedRefundAmount < line.MaxRefundAmount)
            {
                return Errors.Sale.ReturnNoteRequired("partial refunds");
            }
        }

        return Result.Success;
    }

    internal static ErrorOr<Success> ValidatePayoutDestination(
        decimal payoutAmount,
        ReturnPayoutDestination? payoutDestination)
    {
        if (payoutAmount <= 0m)
        {
            return Result.Success;
        }

        if (!payoutDestination.HasValue)
        {
            return Errors.Sale.ReturnPayoutDestinationRequired;
        }

        return Enum.IsDefined(payoutDestination.Value)
            ? Result.Success
            : Errors.Sale.ReturnPayoutDestinationInvalid;
    }
}
