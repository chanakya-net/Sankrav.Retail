using Sankrav.Retail.Application.Common.Security;
namespace Sankrav.Retail.Application.Features.Items.Barcodes.GenerateItemBarcode;

public sealed record GenerateItemBarcodeCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    SessionClaims? Session);
