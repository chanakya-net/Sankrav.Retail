using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.SupplierBills.Services;

public interface ISupplierBillLock
{
    Task<RowLockOutcome> LockSupplierAsync(Guid shopId, Guid supplierId, CancellationToken ct);

    Task LockBillsAsync(Guid shopId, Guid supplierId, IReadOnlyCollection<Guid> billIds, CancellationToken ct);

    Task<bool> LockDocumentAndCheckExpenseAsync(SupplierBill bill, CancellationToken ct);

    Task LockLotsAsync(Guid shopId, Guid supplierId, IReadOnlyCollection<Guid> lotIds, CancellationToken ct);
}
