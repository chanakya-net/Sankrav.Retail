using ErrorOr;
namespace Sankrav.Retail.Application.Common.Errors;

public static partial class Errors
{
    public static class SaleCancellation
    {
        public const string PostingDisabledCode = "SaleCancellation.PostingDisabled";

        public static Error PostingDisabled => Error.Failure(
            PostingDisabledCode,
            "Sale cancellation posting is disabled for this shop.");
        public static Error Forbidden => Error.Forbidden(
            "SaleCancellation.Forbidden",
            "Only an active owner or manager may cancel or preview a sale.");
        public static Error VersionConflict => Error.Conflict(
            "SaleCancellation.VersionConflict",
            "The sale or stock changed. Refresh the preview and retry.");
        public static Error Busy => Error.Conflict("SaleCancellation.Busy", "The sale or stock is busy. Retry the operation.");
        public static Error AlreadyCancelled => Error.Conflict(
            "SaleCancellation.AlreadyCancelled",
            "This sale has already been cancelled.");

        public static Error CollectionsRequireReview => Error.Conflict(
            "SaleCancellation.CollectionsRequireReview",
            "Review collections and the outstanding customer balance before cancelling this invoice.");

        public static Error IncomingReturnCredit(string numbers) => Error.Conflict(
            "SaleCancellation.IncomingReturnCredit",
            $"This invoice received credit from {numbers}. Void the listed returns before cancelling this invoice.");

        public static Error OtherMonthBlocked =>
            Error.Conflict(
                "SaleCancellation.OtherMonthBlocked",
                "Use the return or financial adjustment workflow for a sale from another month.");
    }
}
