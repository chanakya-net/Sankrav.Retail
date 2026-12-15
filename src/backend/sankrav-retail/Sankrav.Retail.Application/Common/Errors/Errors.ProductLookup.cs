using ErrorOr;

namespace Sankrav.Retail.Application.Common.Errors;

public static partial class Errors
{
    public static class ProductLookup
    {
        public static readonly Error CircuitOpen =
            Error.Failure(
                "product.lookup.circuit_open",
                "External product lookup is temporarily unavailable due to repeated failures.");

        public static readonly Error RequestFailed =
            Error.Failure("product.lookup.request_failed", "External product lookup request failed.");

        public static readonly Error Timeout =
            Error.Failure("product.lookup.timeout", "External product lookup timed out.");

        // product.lookup.invalid_response predates the catalogue with three messages; they stay byte-identical.
        public static readonly Error InvalidResponse =
            Error.Failure("product.lookup.invalid_response", "External product lookup returned an invalid response.");

        public static readonly Error InvalidResponseShape =
            Error.Failure("product.lookup.invalid_response", "External product lookup returned an invalid response shape.");

        public static readonly Error MissingProductsArray =
            Error.Failure(
                "product.lookup.invalid_response",
                "External product lookup response does not contain products array.");

        public static Error Failed(int statusCode) =>
            Error.Failure(
                "product.lookup.failed",
                $"External product lookup failed with status code {statusCode}.");
    }
}
