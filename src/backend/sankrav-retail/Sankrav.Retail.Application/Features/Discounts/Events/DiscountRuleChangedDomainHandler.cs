using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Domain.Events;

namespace Sankrav.Retail.Application.Features.Discounts.Events;

public sealed class DiscountRuleChangedDomainHandler(IShopUpdatesNotifier notifier)
{
#pragma warning disable CA1062 // An early guard on event would change handler failure order.
    [LicenceAction(LicenceAction.InternalService)]
    public Task HandleAsync(DiscountRuleChangedDomainEvent @event, CancellationToken cancellationToken)
    {
        return notifier.NotifyShopUpdateAsync(
            "DiscountRuleChanged",
            @event.ShopId,
            @event.DiscountRuleIds,
            @event.OccurredOn,
            cancellationToken);
    }
#pragma warning restore CA1062
}
