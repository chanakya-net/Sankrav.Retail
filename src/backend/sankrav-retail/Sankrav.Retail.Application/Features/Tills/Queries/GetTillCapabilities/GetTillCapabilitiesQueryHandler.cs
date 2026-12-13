using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Features.Tills.Services;

namespace Sankrav.Retail.Application.Features.Tills.Queries.GetTillCapabilities;

public sealed class GetTillCapabilitiesQueryHandler(TillReadService service)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public Task<ErrorOr<TillCapabilitiesDto>> HandleAsync(
        GetTillCapabilitiesQuery query,
        CancellationToken ct) => service.CapabilitiesAsync(query.ShopId, query.ActorUserId, ct);
#pragma warning restore CA1062
}
