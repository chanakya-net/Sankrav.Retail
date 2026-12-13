
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Suppliers.Commands.EditSupplier;

public sealed record EditSupplierCommand(
    SessionClaims Session,
    Guid SupplierId,
    string Name,
    string? ContactPersonName,
    string? ContactPersonPhone,
    string Address,
    string City,
    string? StateCode,
    string Pin,
    bool IsActive,
    bool IsPreferred,
    SupplierRegistrationType RegistrationType = SupplierRegistrationType.Unregistered,
    string? Gstin = null,
    string? Pan = null,
    string? LegalName = null)
{
    public Guid ActorUserId => Session.UserId;
    public Guid ActiveShopId => Session.ActiveShopId.GetValueOrDefault();
}
