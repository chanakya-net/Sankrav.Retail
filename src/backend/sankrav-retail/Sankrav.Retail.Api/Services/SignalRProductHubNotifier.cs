using Sankrav.Retail.Api.Hubs;
using Sankrav.Retail.Api.Services.Realtime;
using Sankrav.Retail.Application.Common.Interfaces;

namespace Sankrav.Retail.Api.Services;

internal sealed class SignalRProductHubNotifier(IAuthorizedRealtimeDispatcher<ProductHub> dispatcher)
    : IProductHubNotifier
{
    public Task NotifyProductCreatedAsync(
        Guid itemId,
        string barcode,
        string name,
        Guid shopId,
        CancellationToken cancellationToken = default)
    {
        return dispatcher.SendShopAsync(
            shopId,
            "ProductAdded",
            new { itemId, barcode, name, shopId },
            cancellationToken);
    }
}
