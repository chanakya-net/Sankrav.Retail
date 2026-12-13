using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Services.Commands.AddService;

public sealed record AddServiceCommand(
    SessionClaims Session,
    string Name,
    string? Description,
    decimal Price,
    string? HsnCode,
    decimal TaxRatePercent,
    bool TaxIncluded,
    bool IsActive,
    GstSupplyClass SupplyClass = GstSupplyClass.Taxable)
{
    public Guid ActorUserId => Session.UserId;
    public Guid ActiveShopId => Session.ActiveShopId.GetValueOrDefault();
}
