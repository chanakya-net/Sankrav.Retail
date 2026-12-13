using ErrorOr;

namespace Sankrav.Retail.Admin.Application.Entitlements;

public sealed class RecordCapacityReceiptCommandHandler(IEntitlementMerchantEvents events)
{
    public Task<ErrorOr<Success>> Handle(RecordCapacityReceiptCommand message, CancellationToken ct)
    {
        var (receipt, body, proof) = message;
        return events.CapacityAsync(receipt, body, proof, ct);
    }
}
