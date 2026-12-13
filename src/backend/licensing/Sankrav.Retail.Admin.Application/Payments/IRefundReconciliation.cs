namespace Sankrav.Retail.Admin.Application.Payments;

public interface IRefundReconciliation
{
    Task<bool> RunOneAsync(CancellationToken ct);
}
