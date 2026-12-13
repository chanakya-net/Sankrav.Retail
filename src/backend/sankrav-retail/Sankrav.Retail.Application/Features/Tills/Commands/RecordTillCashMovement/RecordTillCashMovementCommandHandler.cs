using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Features.Tills.Services;

namespace Sankrav.Retail.Application.Features.Tills.Commands.RecordTillCashMovement;

public sealed class RecordTillCashMovementCommandHandler(TillLifecycleService service)
{
    [LicenceAction(LicenceAction.OperationalCapacity)]
    public Task<ErrorOr<TillSessionDto>> HandleAsync(
        RecordTillCashMovementCommand command,
        CancellationToken ct) => service.MoveAsync(command, ct);
}
