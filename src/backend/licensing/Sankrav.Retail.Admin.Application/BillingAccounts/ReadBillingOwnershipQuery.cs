using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.BillingAccounts;

public interface IBillingOwnershipReader
{
    Task<bool> OwnsAsync(Guid actor, CancellationToken ct);
}

public sealed record ReadBillingOwnershipQuery(Guid MerchantUserId)
{
    public override string ToString() => nameof(ReadBillingOwnershipQuery);
}

public sealed class ReadBillingOwnershipQueryHandler(IBillingOwnershipReader ownership)
{
    public async Task<AccountOwnershipResultV1> Handle(ReadBillingOwnershipQuery query, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(query);
        var owns = await ownership.OwnsAsync(query.MerchantUserId, ct);
        return new AccountOwnershipResultV1(query.MerchantUserId, owns);
    }
}
