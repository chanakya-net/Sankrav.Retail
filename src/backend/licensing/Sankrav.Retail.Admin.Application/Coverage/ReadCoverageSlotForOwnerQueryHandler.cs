using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>Reads a slot assignment for the shop owner under the verified actor-scoped delegation.</summary>
public sealed class ReadCoverageSlotForOwnerQueryHandler(IBillingDelegationAccess access, ICoverageSlotAssignmentStore store)
{
    public Task<ErrorOr<CoverageSlotAssignmentV1>> Handle(ReadCoverageSlotForOwnerQuery message, CancellationToken ct)
    {
        var (proof, account, shop, assignment) = message;
        return access.ExecuteAsync<CoverageSlotAssignmentV1>(proof,
            (_, token) => store.OwnerAsync(account, shop, assignment, token), ct);
    }
}
