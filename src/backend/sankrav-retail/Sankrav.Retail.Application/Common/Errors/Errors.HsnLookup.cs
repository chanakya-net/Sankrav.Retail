using ErrorOr;

namespace Sankrav.Retail.Application.Common.Errors;

public static partial class Errors
{
    public static class HsnLookup
    {
        public static readonly Error RequestFailed =
            Error.Failure("hsn.lookup.request_failed", "HSN lookup request failed.");

        public static readonly Error Timeout =
            Error.Failure("hsn.lookup.timeout", "HSN lookup timed out.");

        public static readonly Error InvalidResponse =
            Error.Failure("hsn.lookup.invalid_response", "HSN lookup returned an invalid response.");

        public static Error Failed(int statusCode) =>
            Error.Failure("hsn.lookup.failed", $"HSN lookup failed with status code {statusCode}.");
    }
}
