using Sankrav.Retail.Application.Features.Items.Barcodes;

namespace Sankrav.Retail.Application.Features.Items.Barcodes.PrintBarcodeLabels;

public sealed record PrintBarcodeLabelsCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    IReadOnlyList<PrintBarcodeLabelItemRequest> Items);
