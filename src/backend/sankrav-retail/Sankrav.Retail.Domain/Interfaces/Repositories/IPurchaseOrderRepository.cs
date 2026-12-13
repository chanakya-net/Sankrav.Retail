using Sankrav.Retail.Domain.ValueObjects;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Interfaces.Repositories;

public sealed record PurchaseOrderListFilter(
    Guid ShopId,
    string? Search,
    PurchaseOrderStatus? Status,
    UtcDateWindow? CreatedWindow,
    int PageNumber,
    int PageSize);

public interface IPurchaseOrderRepository : IRepository<PurchaseOrder>
{
    Task<PurchaseOrder?> GetDetailAsync(Guid purchaseOrderId, CancellationToken cancellationToken = default);
    Task<PurchaseOrder?> GetReceiptDetailAsync(Guid shopId, Guid purchaseOrderId, CancellationToken cancellationToken = default);
    Task<PurchaseOrder?> GetReceiptDetailForUpdateAsync(Guid shopId, Guid purchaseOrderId, CancellationToken cancellationToken = default);
    Task<PurchaseOrder?> GetByShopAndIdAsync(Guid shopId, Guid purchaseOrderId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<PendingPurchaseOrderAlertReadModel>> GetPendingPurchaseOrderAlertsAsync(
        Guid shopId,
        CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<PurchaseOrder> Items, int TotalCount)> GetByShopAsync(
        PurchaseOrderListFilter filter,
        CancellationToken cancellationToken = default);
}

public sealed record PendingPurchaseOrderAlertReadModel(
    Guid PurchaseOrderId,
    string PurchaseOrderNumber,
    string? SupplierName,
    PurchaseOrderStatus Status,
    DateTimeOffset CreatedAt);
