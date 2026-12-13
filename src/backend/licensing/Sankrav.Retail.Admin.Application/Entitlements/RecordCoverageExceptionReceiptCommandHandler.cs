using ErrorOr;

namespace Sankrav.Retail.Admin.Application.Entitlements;

public sealed class RecordCoverageExceptionReceiptCommandHandler(IEntitlementMerchantEvents events)
{
    public Task<ErrorOr<Success>> Handle(RecordCoverageExceptionReceiptCommand message, CancellationToken ct)
    {
        var (receipt, body, proof) = message;
        return events.CoverageExceptionReceiptAsync(receipt, body, proof, ct);
    }
}
