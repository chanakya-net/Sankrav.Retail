using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Features.Tills.Services;

namespace Sankrav.Retail.Application.Features.Tills.Commands.ReviewTillClose;

public sealed class ReviewTillCloseCommandHandler(TillLifecycleService service)
{
    [LicenceAction(LicenceAction.TillCompletion)]
    public Task<ErrorOr<TillSessionDto>> HandleAsync(
        ReviewTillCloseCommand command,
        CancellationToken ct) => service.ReviewAsync(command, ct);
}
