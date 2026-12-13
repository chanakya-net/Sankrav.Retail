using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>Reads one of the account's coverage transfers under the verified delegation.</summary>
public sealed class ReadCoverageTransferQueryHandler(IBillingDelegationAccess access, ICoverageTransferStore store)
{
    public Task<ErrorOr<CoverageTransferV1>> Handle(ReadCoverageTransferQuery message, CancellationToken ct)
    {
        var (proof, account, transfer) = message;
        return access.ExecuteAsync<CoverageTransferV1>(proof,
            (scope, token) => store.ReadAsync(account, scope.ActorId, transfer, token), ct);
    }
}
