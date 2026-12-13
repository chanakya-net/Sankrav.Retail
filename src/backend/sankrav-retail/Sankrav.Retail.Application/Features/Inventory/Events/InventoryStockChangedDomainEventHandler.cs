using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Domain.Events;
namespace Sankrav.Retail.Application.Features.Inventory.Events;

public sealed class InventoryStockChangedDomainHandler(IShopUpdatesNotifier notifier)
{
#pragma warning disable CA1062 // An early guard on event would change handler failure order.
    [LicenceAction(LicenceAction.InternalService)]
    public Task HandleAsync(InventoryStockChangedDomainEvent @event, CancellationToken cancellationToken) =>
        notifier.NotifyShopUpdateAsync("InventoryStockChanged", @event.ShopId, @event.ItemIds, @event.OccurredOn, cancellationToken);
#pragma warning restore CA1062
}
