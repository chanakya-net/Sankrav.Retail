using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>Reads a page of the term's slots under the verified delegation.</summary>
public sealed class ReadCoverageSlotsQueryHandler(IBillingDelegationAccess access, ICoverageSlotAssignmentStore store)
{
    public Task<ErrorOr<CoverageSlotTermV1>> Handle(ReadCoverageSlotsQuery message, CancellationToken ct)
    {
        var (proof, account, term, page) = message;
        return access.ExecuteAsync<CoverageSlotTermV1>(proof, (_, token) => store.ReadAsync(account, term, page, token), ct);
    }
}
