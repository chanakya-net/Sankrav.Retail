using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Time;
using Sankrav.Retail.Application.Features.Exports.Jobs;
using Sankrav.Retail.Application.Features.Exports.ProfitLoss;
using Sankrav.Retail.Application.Features.Exports.ProfitLoss.DTOs;
using Sankrav.Retail.Application.Features.Exports.ProfitLoss.Queries.ExportProfitLoss;
using Sankrav.Retail.Application.Features.Exports.Sales.Services;
using Sankrav.Retail.Application.Features.Sales.Queries.GetProfitLossReport;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Infrastructure.Services.Exports.Streaming;

internal sealed class ProfitLossExportStreamingProducer(
    IUserRepository userRepository,
    IShopRepository shopRepository,
    ProfitLossReportBuilder reportBuilder,
    IProfitLossExcelExportRenderer excelRenderer,
    IExportFileNameBuilder fileNameBuilder,
    IBusinessClock businessClock,
    TimeProvider clock) : IExportStreamingProducer
{
    public ExportJobKind Kind => ExportJobKind.ProfitLoss;

    public async Task<ErrorOr<ExportJobProducedArtifact>> ProduceAsync(
        ExportJobExecutionContext context,
        Stream destination,
        CancellationToken cancellationToken)
    {
        var parsed = ParseParameters(context.ParametersJson);
        if (parsed.IsError)
        {
            return parsed.Errors;
        }

        var parameters = parsed.Value;
        var user = await userRepository.GetByIdAsync(context.RequestedByUserId, cancellationToken);
        if (user is null)
        {
            return Errors.General.NotFound(nameof(user), context.RequestedByUserId);
        }

        var shop = await shopRepository.GetByIdAsync(context.ShopId, cancellationToken);
        if (shop is null)
        {
            return Errors.Shop.ShopNotFound;
        }

        var (from, to) = ProfitLossDateRange.Resolve(
            parameters.From,
            parameters.To,
            businessClock.Today(shop.BusinessTimeZoneId));
        if (!ProfitLossDateRange.IsOrdered(from, to))
        {
            return Errors.Export.InvalidDateRange;
        }

        // Also stops a job queued before the limit existed; the job then fails with this reason.
        if (ProfitLossDateRange.IsTooLong(from, to))
        {
            return Errors.ExportsProfitLoss.DateRangeTooLong;
        }

        var report = await reportBuilder.BuildAsync(
            (context.ShopId, shop.BusinessTimeZoneId),
            (from, to),
            parameters.Type,
            parameters.Search,
            shop.InventoryCostBasisSince,
            cancellationToken);

        var dataset = BuildDataset(shop, user, report, parameters.Format, clock.GetUtcNow());
        await excelRenderer.WriteToStreamAsync(
            dataset.Metadata,
            dataset.Summary,
            dataset.Rows,
            destination,
            cancellationToken);

        var fileName = ProfitLossExcelExportRenderer.BuildFileName(dataset.Metadata);
        var contentType = fileNameBuilder.GetContentType("xlsx");
        return new ExportJobProducedArtifact(fileName, contentType);
    }

    private static (
        ProfitLossExportMetadataDto Metadata,
        ProfitLossExportSummaryDto Summary,
        IAsyncEnumerable<ProfitLossExportRowDto> Rows) BuildDataset(
        Shop shop,
        User user,
        ProfitLossReportBuildResult report,
        string format,
        DateTimeOffset generatedAt)
    {
        var metadata = ProfitLossExportProjection.ToMetadata(shop, user, report, format, generatedAt);
        var summary = ProfitLossExportProjection.ToSummary(report.Summary);
        var rows = report.Items
            .Select(ProfitLossExportProjection.ToRow)
            .ToAsyncEnumerable();

        return (metadata, summary, rows);
    }

    private static ErrorOr<ProfitLossJobParameters> ParseParameters(string parametersJson)
    {
        var parsedDoc = ExportJobParameterReader.ParseObject(parametersJson);
        if (parsedDoc.IsError)
        {
            return parsedDoc.Errors;
        }

        using var document = parsedDoc.Value;
        var root = document.RootElement;
        if (!ExportJobParameterReader.TryGetOptionalString(root, "format", out var format))
        {
            return Errors.ExportJob.InvalidParameters;
        }

        var normalizedFormat = format ?? "xlsx";
        if (!string.Equals(normalizedFormat, "xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return Errors.Export.UnsupportedFormat;
        }

        if (!ExportJobParameterReader.TryGetOptionalDate(root, "from", out var from)
            || !ExportJobParameterReader.TryGetOptionalDate(root, "to", out var to)
            || !ExportJobParameterReader.TryGetOptionalString(root, "type", out var type)
            || !ExportJobParameterReader.TryGetOptionalString(root, "search", out var search))
        {
            return Errors.ExportJob.InvalidParameters;
        }

        return new ProfitLossJobParameters("xlsx", from, to, type, search);
    }

    private sealed record ProfitLossJobParameters(
        string Format,
        DateOnly? From,
        DateOnly? To,
        string? Type,
        string? Search);
}
