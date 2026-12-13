using ErrorOr;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Security;

namespace Sankrav.Retail.Application.Common.Licensing;

public interface ICoverageTransferReceiver
{
    Task<ErrorOr<Success>> ReceiveAsync(TransferCommandV1 command, byte[] body,
        VerifiedServiceAssertion proof, CancellationToken ct);
}
