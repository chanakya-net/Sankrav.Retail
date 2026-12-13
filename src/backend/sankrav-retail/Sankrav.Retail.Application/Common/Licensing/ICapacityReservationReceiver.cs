using ErrorOr;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Security;

namespace Sankrav.Retail.Application.Common.Licensing;

public interface ICapacityReservationReceiver
{
    Task<ErrorOr<Success>> ReceiveAsync(CapacityReservationV1 command, byte[] body, VerifiedServiceAssertion proof,
        CancellationToken ct);
}
