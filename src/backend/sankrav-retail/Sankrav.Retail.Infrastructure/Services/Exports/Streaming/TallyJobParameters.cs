using System.Text.Json;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Exports.Sales.Queries.ExportSales;
using Sankrav.Retail.Application.Features.Exports.Tally;

namespace Sankrav.Retail.Infrastructure.Services.Exports.Streaming;

internal sealed record TallyJobParameters(DateOnly From, DateOnly To, TallyExportScope Scope)
{
    public static ErrorOr<TallyJobParameters> Read(JsonElement root)
    {
        if (!ExportJobParameterReader.TryGetRequiredDate(root, "from", out var from)
            || !ExportJobParameterReader.TryGetRequiredDate(root, "to", out var to))
        {
            return Errors.ExportJob.InvalidParameters;
        }

        if (from == DateOnly.MinValue || to == DateOnly.MaxValue)
        {
            return Errors.TallyExport.SelectionInvalid;
        }

        if (SalesExportRange.Validate(from, to) is { } rangeError)
        {
            return rangeError;
        }

        if (!ExportJobParameterReader.TryGetOptionalString(root, "scope", out var rawScope))
        {
            return Errors.ExportJob.InvalidParameters;
        }

        var scopeText = rawScope ?? nameof(TallyExportScope.All);
        if (!TallyStreamingHelpers.TryParseNonOpeningScope(scopeText, out var scope))
        {
            return Errors.TallyExport.SelectionInvalid;
        }

        return new TallyJobParameters(from, to, scope);
    }
}
