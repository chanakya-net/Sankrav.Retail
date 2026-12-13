using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Features.Tills.Services;

namespace Sankrav.Retail.Application.Features.Tills.Commands.CreateTill;

public sealed class CreateTillCommandHandler(TillLifecycleService service)
{
    [LicenceAction(LicenceAction.OperationalCapacity)]
    public Task<ErrorOr<TillDto>> HandleAsync(CreateTillCommand command, CancellationToken ct) => service.CreateAsync(command, ct);
}
