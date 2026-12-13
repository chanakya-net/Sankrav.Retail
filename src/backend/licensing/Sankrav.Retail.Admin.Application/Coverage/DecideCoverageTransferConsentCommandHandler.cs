using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>
/// A billing owner's explicit accept or revoke of exactly one purpose of one proposal. Both billing accounts are
/// locked in canonical order before the live owner row, so a consent can never race an ownership change on either
/// side. The decision binds the displayed proposal revision, terms digest and the owner's membership revision.
/// </summary>
public sealed class DecideCoverageTransferConsentCommandHandler(IBillingDelegationAccess access, ICoverageTransferStore store)
{
    public Task<ErrorOr<CoverageTransferV1>> Handle(DecideCoverageTransferConsentCommand message, CancellationToken ct)
    {
        var (proof, account, transfer, purpose, kind, decision) = message;
        return access.ExecutePairAsync<CoverageTransferV1>(proof,
            token => store.CounterpartyAsync(account, transfer, token),
            (scope, token) => decision.IsValid()
                ? store.DecideAsync(account, scope.ActorId, transfer, (purpose, kind), decision, token)
                : Task.FromResult<ErrorOr<CoverageTransferV1>>(Errors.Coverage.TransferInvalid), ct);
    }
}
