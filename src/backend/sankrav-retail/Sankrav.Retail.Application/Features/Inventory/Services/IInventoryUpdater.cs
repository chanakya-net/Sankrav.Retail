using ErrorOr;
using DomainInventory = Sankrav.Retail.Domain.Entities.Inventory;

namespace Sankrav.Retail.Application.Features.Inventory.Services;

public sealed class InventoryUpdateContext
{
    internal Dictionary<Guid, DomainInventory> ByItemId { get; } = [];
    internal HashSet<Guid> AddedItemIds { get; } = [];
}

public interface IInventoryUpdater
{
    Task<ErrorOr<DomainInventory>> GetOrUpdateAsync(
        Guid shopId,
        Guid itemId,
        decimal quantityToAdd,
        Guid actorUserId,
        InventoryUpdateContext context,
        CancellationToken cancellationToken);
}
