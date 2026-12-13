using ErrorOr;
using Sankrav.Retail.Application.Features.Items.DTOs;

namespace Sankrav.Retail.Application.Common.Interfaces;

public interface IItemCatalogStreamingService
{
    Task<ErrorOr<Success>> ValidateAccessAsync(
        Guid userId,
        Guid activeShopId,
        CancellationToken cancellationToken);

    IAsyncEnumerable<ItemCatalogEntryDto> StreamByShopAsync(
        Guid activeShopId,
        CancellationToken cancellationToken);
}
