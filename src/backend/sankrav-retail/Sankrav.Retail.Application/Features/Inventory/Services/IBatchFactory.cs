using Sankrav.Retail.Application.Features.Sales.Services;
using ErrorOr;
using Sankrav.Retail.Application.Features.Inventory.Commands.AddInventoryBatch;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Inventory.Services;

/// <param name="LedgerEntry">The goods-received payable; null exactly when the receipt value rounds to zero.</param>
/// <param name="ReceiptValue">The receipt's authoritative total, recorded for every receipt.</param>
public sealed record BatchCreationResult(
    InventoryBatch Batch,
    StockTransaction StockTransaction,
    SupplierLedgerEntry? LedgerEntry,
    PurchaseReceiptValue? ReceiptValue = null,
    SalesGstMode SalesGstMode = SalesGstMode.Undeclared);

public interface IBatchFactory
{
    Task<ErrorOr<BatchCreationResult>> CreateBatchAsync(
        Guid shopId,
        Guid itemId,
        InboundInventoryLineInput row,
        Supplier supplier,
        Guid actorUserId,
        CancellationToken cancellationToken);

    Task<ErrorOr<BatchCreationResult>> CreateBatchAsync(
        Guid shopId,
        Guid itemId,
        AddInventoryBatchRowCommand row,
        Supplier supplier,
        Guid actorUserId,
        CancellationToken cancellationToken);
}
