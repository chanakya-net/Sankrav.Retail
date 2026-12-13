using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Features.Tills.Services;

namespace Sankrav.Retail.Application.Features.Tills.Commands.CloseTill;

public sealed class CloseTillCommandHandler(TillLifecycleService service)
{
    [LicenceAction(LicenceAction.TillCompletion)]
    public Task<ErrorOr<TillSessionDto>> HandleAsync(CloseTillCommand command, CancellationToken ct) => service.CloseAsync(command, ct);
}
