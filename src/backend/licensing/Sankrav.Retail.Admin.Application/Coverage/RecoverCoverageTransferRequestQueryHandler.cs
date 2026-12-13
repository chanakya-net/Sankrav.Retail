using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>Recovers the caller's coverage transfer request by its operation key under the verified delegation.</summary>
public sealed class RecoverCoverageTransferRequestQueryHandler(IBillingDelegationAccess access, ICoverageTransferStore store)
{
    public Task<ErrorOr<CoverageTransferV1>> Handle(RecoverCoverageTransferRequestQuery message, CancellationToken ct)
    {
        var (proof, source, term, key) = message;
        return access.ExecuteAsync<CoverageTransferV1>(proof,
            (scope, token) => store.RecoverAsync(source, term, scope.ActorId, key, token), ct);
    }
}
