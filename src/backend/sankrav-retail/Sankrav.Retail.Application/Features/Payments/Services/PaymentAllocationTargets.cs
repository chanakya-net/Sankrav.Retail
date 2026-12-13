using Sankrav.Retail.Application.Features.Payments.DTOs;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Payments.Services;

internal static class PaymentAllocationTargets
{
    internal static Guid[] BillIds(IReadOnlyList<PaymentAllocationRequest> requests)
    {
        return requests.Where(a => a.TargetType == PaymentAllocationTargetType.SupplierBill).Select(a => a.TargetId).ToArray();
    }
}
