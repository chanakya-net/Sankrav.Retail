using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Features.Tills.Services;

namespace Sankrav.Retail.Application.Features.Tills.Commands.OpenTill;

public sealed class OpenTillCommandHandler(TillLifecycleService service)
{
    [LicenceAction(LicenceAction.OperationalCapacity)]
    public Task<ErrorOr<TillSessionDto>> HandleAsync(OpenTillCommand command, CancellationToken ct) => service.OpenAsync(command, ct);
}
