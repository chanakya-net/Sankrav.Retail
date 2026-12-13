using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>
/// Records a proposed source/destination transfer of one named shop. The request is evidence only: it carries
/// zero consents and never touches affiliation, coverage, grants, payments or entitlement publication.
/// </summary>
public sealed class RequestCoverageTransferCommandHandler(IBillingDelegationAccess access, ICoverageTransferStore store)
{
    public Task<ErrorOr<CoverageTransferV1>> Handle(RequestCoverageTransferCommand message, CancellationToken ct)
    {
        var (proof, source, term, command) = message;
        return access.ExecutePairAsync<CoverageTransferV1>(proof,
            _ => Task.FromResult<Guid?>(command.DestinationAccountId),
            (scope, token) => command.IsValid() && command.DestinationAccountId != source
                ? store.RequestAsync(source, term, scope.ActorId, command, token)
                : Task.FromResult<ErrorOr<CoverageTransferV1>>(Errors.Coverage.TransferInvalid), ct);
    }
}
