using Sankrav.Retail.Application.Common.Security;
namespace Sankrav.Retail.Application.Features.Suppliers.Commands.DeleteSupplier;

public sealed record DeleteSupplierCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    Guid SupplierId,
    SessionClaims? Session);
