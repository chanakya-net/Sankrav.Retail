using ErrorOr;

namespace Sankrav.Retail.Admin.Application.Entitlements;

public sealed class RecordCoverageTransferConsentCommandHandler(IEntitlementMerchantEvents events)
{
    public Task<ErrorOr<Success>> Handle(RecordCoverageTransferConsentCommand message, CancellationToken ct)
    {
        var (consent, body, proof) = message;
        return events.CoverageTransferConsentAsync(consent, body, proof, ct);
    }
}
