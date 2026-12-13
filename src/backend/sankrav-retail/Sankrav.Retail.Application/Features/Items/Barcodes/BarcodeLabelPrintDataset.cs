namespace Sankrav.Retail.Application.Features.Items.Barcodes;

public sealed record BarcodeLabelPrintDataset(
    IReadOnlyList<BarcodeLabelPrintRow> Rows);
