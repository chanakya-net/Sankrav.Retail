using ErrorOr;

namespace Sankrav.Retail.Application.Common.Errors;

public static partial class Errors
{
    public static class Account
    {
        public static Error SecondFactorNeeded =>
            Error.Forbidden("Account.SecondFactorNeeded", "Continue with two-step verification.");

        public static Error AccessUnavailable =>
            Error.Failure("Account.AccessUnavailable", "Account access is temporarily unavailable. Try again.");

        public static Error AccessDenied =>
            Error.Forbidden("Account.AccessDenied", "This account cannot sign in.");

        public static Error EmailNeeded =>
            Error.Forbidden("Account.EmailNeeded", "Verify an email address at Sankrav Account.");

        public static Error Restart =>
            Error.Unauthorized("Account.Restart", "Start sign-in again.");
    }
}
