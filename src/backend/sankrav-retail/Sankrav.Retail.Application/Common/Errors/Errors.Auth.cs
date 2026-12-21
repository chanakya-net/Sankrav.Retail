using ErrorOr;

namespace Sankrav.Retail.Application.Common.Errors;

public static partial class Errors
{
    public static class Auth
    {
        public static Error UserNotFound =>
            Error.NotFound("Auth.UserNotFound", "User not found.");

        public static Error InvalidRefreshToken =>
            Error.Unauthorized("Auth.InvalidRefreshToken", "The refresh token is invalid or has expired.");

        public static Error SessionInvalidated =>
            Error.Unauthorized("Auth.SessionInvalidated", "Sign in again to continue.");

        public static Error SessionNotFound =>
            Error.NotFound("Auth.SessionNotFound", "That device session was not found.");

        public static Error SessionInvalid =>
            Error.Unauthorized("Auth.SessionInvalid", "The session is no longer valid.");
    }
}
