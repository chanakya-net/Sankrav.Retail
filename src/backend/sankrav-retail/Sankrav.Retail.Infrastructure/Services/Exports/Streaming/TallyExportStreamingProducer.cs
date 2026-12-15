using Sankrav.Retail.Shared.Web.Persistence;
using System.Data;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Exports.Jobs;
using Sankrav.Retail.Application.Features.Exports.Sales.Queries.ExportSales;
using Sankrav.Retail.Application.Features.Exports.Sales.Services;
using Sankrav.Retail.Application.Features.Exports.Tally;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Sankrav.Retail.Infrastructure.Services.Exports.Streaming;

internal sealed class TallyExportStreamingProducer(
    ApplicationDbContext db,
    TallyExportSnapshotSource source,
    TallyLedgerPreparer ledgerPreparer,
    TallyExportXml xml,
    TimeProvider clock) : IExportStreamingProducer
{
    public ExportJobKind Kind => ExportJobKind.Tally;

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
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken);
        await db.SetReadOnlyAsync(cancellationToken);
        var settings = await db.ShopTallySettings
            .AsNoTracking()
            .SingleOrDefaultAsync(row => row.ShopId == context.ShopId, cancellationToken);
        if (settings is null
                || !TallyProfileRules.IsName(settings.CompanyName))
        {
            return Errors.TallyExport.ProfileMissing;
        }

        var shop = await db.Shops
            .AsNoTracking()
            .SingleOrDefaultAsync(row => row.Id == context.ShopId, cancellationToken);
        if (shop is null)
        {
            return Errors.Shop.ShopNotFound;
        }

        return await RenderUntrackedAsync((shop, settings), parameters, now, transaction, destination, cancellationToken);
    }

    private async Task<ErrorOr<ExportJobProducedArtifact>> RenderUntrackedAsync(
        (Shop Shop, ShopTallySettings Settings) merchant,
        TallyJobParameters parameters,
        DateTimeOffset now,
        IDbContextTransaction transaction,
        Stream destination,
        CancellationToken cancellationToken)
    {
        var (shop, settings) = merchant;
        var context = await ledgerPreparer.PrepareAsync(
            shop.Id,
            settings,
            parameters.Scope,
            cancellationToken);
        if (context.IsError)
        {
            return context.Errors;
        }

        var (profile, ledgers, masterBudget) = context.Value;
        var render = new TallyRenderRequest(
            shop.Id,
            parameters.From,
            parameters.To,
            parameters.Scope,
            TallyExportMode.Full,
            now,
            BatchId: null);
        var prepared = await source.LoadAsync(
            render,
            shop,
            profile,
            ledgers,
            transaction,
            masterBudget,
            cancellationToken);
        if (prepared.IsError)
        {
            return prepared.Errors;
        }

        var written = await xml.WriteToStreamAsync(render, prepared.Value, destination, cancellationToken);
        if (written.IsError)
        {
            return written.Errors;
        }

        var metadata = written.Value.Metadata;
        var resultMetadataJson = TallyStreamingHelpers.SerializeMetadata(
            batchId: null,
            metadata.MasterCount,
            metadata.VoucherCount,
            metadata.AlterCount,
            metadata.CancelCount);
        return new ExportJobProducedArtifact(metadata.FileName, metadata.ContentType, resultMetadataJson);
    }

    private static ErrorOr<TallyJobParameters> ParseParameters(string parametersJson)
    {
        var parsedDoc = ExportJobParameterReader.ParseObject(parametersJson);
        if (parsedDoc.IsError)
        {
            return parsedDoc.Errors;
        }

        using var document = parsedDoc.Value;
        var root = document.RootElement;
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

    private sealed record TallyJobParameters(DateOnly From, DateOnly To, TallyExportScope Scope);
}
