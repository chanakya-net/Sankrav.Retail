using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Domain.Events;

namespace Sankrav.Retail.Application.Features.Inventory.Events;

public sealed class InventoryBatchPricingChangedDomainHandler(IShopUpdatesNotifier notifier)
{
#pragma warning disable CA1062 // An early guard on event would change handler failure order.
    [LicenceAction(LicenceAction.InternalService)]
    public Task HandleAsync(InventoryBatchPricingChangedDomainEvent @event, CancellationToken cancellationToken)
    {
        return notifier.NotifyShopUpdateAsync(
            "InventoryBatchPricingChanged",
            @event.ShopId,
            [@event.ItemId],
            @event.OccurredOn,
            cancellationToken);
    }
#pragma warning restore CA1062
}
