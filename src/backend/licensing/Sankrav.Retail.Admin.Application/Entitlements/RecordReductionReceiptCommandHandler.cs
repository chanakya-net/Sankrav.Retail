using ErrorOr;

namespace Sankrav.Retail.Admin.Application.Entitlements;

public sealed class RecordReductionReceiptCommandHandler(IEntitlementMerchantEvents events)
{
    public Task<ErrorOr<Success>> Handle(RecordReductionReceiptCommand message, CancellationToken ct)
    {
        var (receipt, body, proof) = message;
        return events.ReductionAsync(receipt, body, proof, ct);
    }
}
