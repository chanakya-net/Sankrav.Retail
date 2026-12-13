using ErrorOr;

namespace Sankrav.Retail.Admin.Application.Entitlements;

public sealed class RecordCoverageTransferReceiptCommandHandler(IEntitlementMerchantEvents events)
{
    public Task<ErrorOr<Success>> Handle(RecordCoverageTransferReceiptCommand message, CancellationToken ct)
    {
        var (receipt, body, proof) = message;
        return events.TransferReceiptAsync(receipt, body, proof, ct);
    }
}
