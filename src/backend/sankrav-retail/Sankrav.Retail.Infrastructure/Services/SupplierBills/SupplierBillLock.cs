using Sankrav.Retail.Application.Common.Gst;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Application.Features.SupplierBills.Services;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Retail.Shared.Web.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Services.SupplierBills;

internal sealed class SupplierBillLock(ApplicationDbContext db, ISupplierGstDocumentGuard documents) : ISupplierBillLock
{
    public async Task<RowLockOutcome> LockSupplierAsync(Guid shopId, Guid supplierId, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Supplier bill locks require a transaction.");
        }

        await db.SetLockTimeoutAsync(LockWait.Standard, ct);
        var supplier = await db
            .Set<Sankrav.Retail.Domain.Entities.Supplier>()
            .Where(row => row.Id == supplierId
            && row.ShopId == shopId)
            .ForNoKeyUpdate()
            .Select(row => row.Id)
            .ToListAsync(ct);
        return supplier.Count == 0 ? RowLockOutcome.NotFound : RowLockOutcome.Acquired;
    }

    public async Task LockBillsAsync(Guid shopId, Guid supplierId, IReadOnlyCollection<Guid> billIds, CancellationToken ct)
    {
        if (billIds.Count == 0)
        {
            return;
        }

        // Move xmin as well as taking the row lock. Limit the locks to this supplier before checking the requested ids.
        // Raw SQL reason: The ordered no-op update intentionally advances xmin as well as acquiring the existing row lock.
        await db.Database.ExecuteSqlAsync($"""
            UPDATE supplier_bills SET document_total = document_total
            WHERE id IN (
                SELECT id FROM supplier_bills
                WHERE shop_id = {shopId} AND supplier_id = {supplierId} AND id = ANY({billIds.ToArray()})
                ORDER BY id FOR NO KEY UPDATE
            )
            """, ct);
    }

    public Task<bool> LockDocumentAndCheckExpenseAsync(SupplierBill bill, CancellationToken ct) =>
        documents.LockAndCheckExpenseForBillAsync(
            bill.ShopId,
            bill.SupplierGstin,
            bill.FiscalYearStart,
            bill.SupplierDocumentNumberKey,
            bill.DocumentType,
            ct);

    public async Task LockLotsAsync(Guid shopId, Guid supplierId, IReadOnlyCollection<Guid> lotIds, CancellationToken ct)
    {
        if (lotIds.Count == 0)
        {
            return;
        }

        // Raw SQL reason: The ordered no-op update intentionally advances xmin as well as acquiring the existing row lock.
        await db.Database.ExecuteSqlAsync($"""
            UPDATE purchase_receipt_values SET received_quantity = received_quantity
            WHERE id IN (
                SELECT id FROM purchase_receipt_values
                WHERE shop_id = {shopId} AND supplier_id = {supplierId} AND id = ANY({lotIds.ToArray()})
                ORDER BY id FOR NO KEY UPDATE
            )
            """, ct);
    }
}
