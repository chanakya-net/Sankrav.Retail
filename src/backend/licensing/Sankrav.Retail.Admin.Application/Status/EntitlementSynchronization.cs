using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Status;

public interface IEntitlementSynchronizationReader
{
    Task<IReadOnlyDictionary<Guid, EntitlementSynchronizationV1>> ReadAsync(Guid account, Guid[] shops, CancellationToken ct);
    Task<bool> HasEnforcedShopAsync(Guid account, CancellationToken ct);
}

internal static class EntitlementSynchronization
{
    internal static Task<IReadOnlyDictionary<Guid, EntitlementSynchronizationV1>> ReadPageAsync(
        this IEntitlementSynchronizationReader reader, Guid account, IReadOnlyList<AccountTermRow> rows, CancellationToken ct) =>
        reader.ReadAsync(account, [.. rows.Take(SubscriptionStatusV1.PageSize).SelectMany(row => row.CoveredShops)
            .Select(shop => shop.ShopId).Distinct()], ct);
}
