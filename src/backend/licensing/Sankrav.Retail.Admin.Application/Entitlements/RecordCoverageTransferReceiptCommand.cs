using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Security;

namespace Sankrav.Retail.Admin.Application.Entitlements;

/// <summary>
/// The merchant's receipt for an approved coverage transfer.
/// It carries the decoded event, the exact signed <paramref name="Body"/> and the service assertion verified for it.
/// </summary>
public sealed record RecordCoverageTransferReceiptCommand(
    TransferReceiptV1 Receipt,
    byte[] Body,
    VerifiedServiceAssertion Proof)
{
    /// <summary>The event, the body and the proof are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(RecordCoverageTransferReceiptCommand);
}
