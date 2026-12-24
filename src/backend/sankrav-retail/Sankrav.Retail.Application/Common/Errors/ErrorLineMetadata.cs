using System.Text.Json.Serialization;
using ErrorOr;

namespace Sankrav.Retail.Application.Common.Errors;

/// <summary>Identifies a specific sale line (1-based position, name, and barcode/code) that caused a checkout refusal.</summary>
/// <param name="TaxRatePercent">The rate to put back on the line, when the refusal is about its GST rate.</param>
public sealed record AffectedSaleLine(
    int LineNumber,
    string ItemName,
    string Barcode,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] decimal? TaxRatePercent = null);

public static class ErrorLineMetadata
{
    public const string Key = "affectedItems";

#pragma warning disable CA1062 // An explicit null guard on lines would change exception behavior.
    public static Error WithAffectedLines(this Error error, IReadOnlyList<AffectedSaleLine> lines)
    {
        if (lines.Count == 0)
        {
            return error;
        }

        var metadata = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            [Key] = lines,
        };

        return error.Type switch
        {
            ErrorType.Conflict => Error.Conflict(error.Code, error.Description, metadata),
            ErrorType.Forbidden => Error.Forbidden(error.Code, error.Description, metadata),
            ErrorType.NotFound => Error.NotFound(error.Code, error.Description, metadata),
            ErrorType.Unauthorized => Error.Unauthorized(error.Code, error.Description, metadata),
            _ => Error.Validation(error.Code, error.Description, metadata),
        };
    }
#pragma warning restore CA1062
}
