using Sankrav.Retail.Api.Hubs;
using Sankrav.Retail.Api.Services.Realtime;
using Sankrav.Retail.Application.Common.Interfaces;

namespace Sankrav.Retail.Api.Services;

internal sealed class SignalRShopUpdatesNotifier(IAuthorizedRealtimeDispatcher<ShopUpdatesHub> dispatcher)
    : IShopUpdatesNotifier
{
    public Task NotifyShopUpdateAsync(
        string eventType,
        Guid shopId,
        IReadOnlyCollection<Guid> changedIds,
        DateTimeOffset occurredOn,
        CancellationToken cancellationToken = default)
    {
        return dispatcher.SendShopAsync(
            shopId,
            "ShopUpdated",
            new { eventType, shopId, changedIds, occurredOn },
            cancellationToken);
    }
}
