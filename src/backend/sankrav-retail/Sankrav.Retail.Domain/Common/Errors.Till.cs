using ErrorOr;

namespace Sankrav.Retail.Domain.Common;

public static partial class Errors
{
    public static class Till
    {
        public static Error SettlementEvidenceInvalid =>
            Error.Validation(
                "Till.SettlementEvidenceInvalid",
                "Give one settlement disposition with a reason. A tender or drawer is allowed only when money moves.");

        public static Error TenderRequired =>
            Error.Validation("Till.TenderRequired", "A concrete known external tender is required.");

        public static Error CloseReasonRequired =>
            Error.Validation("Till.CloseReasonRequired", "Variance and overdue finalization require a reason.");

        public static Error NameInvalid =>
            Error.Validation("Till.NameInvalid", "A till name between 1 and 100 characters is required.");
    }
}
