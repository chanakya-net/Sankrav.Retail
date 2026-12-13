using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Services.Commands.UpdateService;

public sealed record UpdateServiceCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    Guid ServiceId,
    string Name,
    string? Description,
    decimal Price,
    string? HsnCode,
    decimal? TaxRatePercent,
    bool TaxIncluded,
    SessionClaims? Session,
    GstSupplyClass SupplyClass = GstSupplyClass.Taxable);
