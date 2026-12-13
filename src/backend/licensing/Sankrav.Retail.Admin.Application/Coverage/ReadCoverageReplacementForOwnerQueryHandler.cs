using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>Reads a coverage replacement for the shop owner under the verified actor-scoped delegation.</summary>
public sealed class ReadCoverageReplacementForOwnerQueryHandler(IBillingDelegationAccess access, ICoverageReplacementStore store)
{
    public Task<ErrorOr<CoverageReplacementV1>> Handle(ReadCoverageReplacementForOwnerQuery message, CancellationToken ct)
    {
        var (proof, account, shop, replacement) = message;
        return access.ExecuteAsync<CoverageReplacementV1>(proof,
            (_, token) => store.OwnerAsync(account, shop, replacement, token), ct);
    }
}
