using ErrorOr;

namespace Sankrav.Retail.Domain.Common;

public static partial class Errors
{
    public static class LicenceEnforcement
    {
        public static Error AlreadyActivated => Error.Conflict("LicenceEnforcement.AlreadyActivated",
            "Licence enforcement is already active for this shop and its activation time cannot change.");
    }
}
