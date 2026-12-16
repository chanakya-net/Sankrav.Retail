using ErrorOr;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Features.Tills.Services;

namespace Sankrav.Retail.Application.Features.Tills.Commands.OpenPersonalTill;

public sealed class OpenPersonalTillCommandHandler(TillLifecycleService service)
{
    [LicenceAction(LicenceAction.OperationalCapacity)]
    public Task<ErrorOr<TillSessionDto>> HandleAsync(OpenPersonalTillCommand command, CancellationToken ct) =>
        service.OpenPersonalAsync(command, ct);
}
