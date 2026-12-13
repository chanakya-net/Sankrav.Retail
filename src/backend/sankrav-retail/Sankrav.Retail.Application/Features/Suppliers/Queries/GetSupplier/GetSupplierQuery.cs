namespace Sankrav.Retail.Application.Features.Suppliers.Queries.GetSupplier;

public sealed record GetSupplierQuery(Guid UserId, Guid ShopId, Guid SupplierId);
