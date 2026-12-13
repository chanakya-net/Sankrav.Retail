using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class OperationReceiptRepository(ApplicationDbContext context) : IOperationReceiptRepository
{
    public Task<OperationReceipt?> GetCompletedAsync(
        Guid shopId,
        FinancialOperationType operationType,
        string operationKey,
        CancellationToken cancellationToken = default) =>
        context.OperationReceipts
            .AsNoTracking()
            .SingleOrDefaultAsync(
                r => r.ShopId == shopId
                    && r.OperationType == operationType
                    && r.OperationKey == operationKey
                    && r.Status == OperationReceiptStatus.Completed,
                cancellationToken);
}
