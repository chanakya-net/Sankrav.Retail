using ErrorOr;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Security;

namespace Sankrav.Retail.Application.Common.Licensing;

public interface ICoverageExceptionReceiver
{
    Task<ErrorOr<Success>> ReceiveAsync(CoverageExceptionCommandV1 command, byte[] body,
        VerifiedServiceAssertion proof, CancellationToken ct);
}
