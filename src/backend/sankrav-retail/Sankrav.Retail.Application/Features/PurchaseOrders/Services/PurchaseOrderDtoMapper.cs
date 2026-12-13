using Sankrav.Retail.Application.Features.PurchaseOrders.DTOs;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.PurchaseOrders.Services;

public static class PurchaseOrderDtoMapper
{
    private static readonly IReadOnlyDictionary<Guid, Item> EmptyItems = new Dictionary<Guid, Item>();

    internal static async Task<IReadOnlyDictionary<Guid, Item>> LoadLineItemsAsync(
        IItemRepository itemRepository,
        Guid shopId,
        PurchaseOrder po,
        CancellationToken cancellationToken)
    {
        if (po.Lines.Count == 0)
        {
            return EmptyItems;
        }

        var itemIds = po.Lines.Select(line => line.ItemId).Distinct().ToArray();
        var items = await itemRepository.GetByIdsAsync(shopId, itemIds, cancellationToken);
        return items is { Count: > 0 } ? items.ToDictionary(item => item.Id) : EmptyItems;
    }

#pragma warning disable CA1062 // An explicit null guard on po would change exception behavior.
    public static PurchaseOrderListItemDto ToListItem(PurchaseOrder po) =>
        new(
            po.Id,
            po.PurchaseOrderNumber,
            po.Status,
            po.SupplierName,
            po.SupplierReference,
            po.Lines.Count,
            po.Lines.Sum(line => line.ExpectedQuantity),
            po.Lines.Sum(line => line.ReceivedQuantity),
            po.ExpectedTotal,
            po.CreatedAt);
#pragma warning restore CA1062

#pragma warning disable CA1062 // An explicit null guard on po would change exception behavior.
    public static PurchaseOrderDetailDto ToDetail(
        PurchaseOrder po,
        IReadOnlyDictionary<Guid, Item>? itemsById = null) =>
        new(
            po.Id,
            po.PurchaseOrderNumber,
            po.Status,
            po.SupplierId,
            po.OrderDate,
            po.ExpectedDeliveryDate,
            po.SupplierReferenceNumber,
            po.Notes,
            po.Lines.Select(line => ToLineDto(line, itemsById)).ToList(),
            po.ExpectedTotal,
            po.CreatedAt,
            po.CancellationReason,
            po.SupplierName,
            po.SupplierReference,
            po.Lines.Sum(l => l.ReceivedQuantity),
            po.Receipts.OrderByDescending(r => r.ReceivedAt).Select(ToReceiptDto).ToList(),
            po.ClosedAt,
            po.ClosedBy,
            po.CloseReason);
#pragma warning restore CA1062

    private static PurchaseOrderLineDto ToLineDto(
        PurchaseOrderLine line,
        IReadOnlyDictionary<Guid, Item>? itemsById) =>
        new(
            line.Id,
            line.ItemId,
            line.Description,
            line.ExpectedQuantity,
            line.ReceivedQuantity,
            line.RemainingQuantity,
            line.UnitCost,
            line.LineTotal,
            DefaultTaxRatePercent: itemsById is not null && itemsById.TryGetValue(line.ItemId, out var item)
                ? ResolveDefaultTaxRate(item)
                : null);

    private static decimal? ResolveDefaultTaxRate(Item item) =>
        item.DefaultTaxRatePercent > 0m
        || item.SupplyClass != GstSupplyClass.Taxable
        || !string.IsNullOrWhiteSpace(item.HsnCode)
        || item.SalesGstApprovedRevision.HasValue
            ? item.DefaultTaxRatePercent
            : null;

    private static PurchaseOrderReceiptDto ToReceiptDto(PurchaseOrderReceipt receipt) =>
        new(
            receipt.Id,
            receipt.ReceiptNumber,
            receipt.ReceivedAt,
            receipt.ReferenceNumber,
            receipt.Notes,
            receipt.CreatedBy,
            null,
            receipt.Lines.Select(line => new PurchaseOrderReceiptLineDto(
                line.Id,
                line.PurchaseOrderLineId,
                line.ItemId,
                line.InventoryBatchId,
                line.InventoryBatch?.BatchNumber,
                line.InventoryBatch?.IsVoided,
                line.StockTransactionId,
                line.Quantity,
                line.TotalPurchaseCost,
                line.UnitCost,
                line.Mrp,
                line.SalesPrice,
                line.TaxRatePercent,
                line.TaxIncluded,
                line.PurchaseTaxIncluded,
                line.ClientLineId)).ToList());
}
