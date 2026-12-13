using Sankrav.Retail.Application.Common.Security;
namespace Sankrav.Retail.Application.Features.Inventory.Commands.VoidAdjustment;

public sealed record VoidAdjustmentCommand(
    Guid AdjustmentId,
    Guid ActorUserId,
    Guid ActiveShopId,
    string Reason,
    SessionClaims? Session);
