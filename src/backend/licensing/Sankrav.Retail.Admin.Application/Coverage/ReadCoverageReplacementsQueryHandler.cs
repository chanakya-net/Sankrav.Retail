using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>Reads a page of the term's coverage replacements under the verified delegation.</summary>
public sealed class ReadCoverageReplacementsQueryHandler(IBillingDelegationAccess access, ICoverageReplacementStore store)
{
    public Task<ErrorOr<CoverageReplacementPreviewV1>> Handle(ReadCoverageReplacementsQuery message, CancellationToken ct)
    {
        var (proof, account, term, page) = message;
        return access.ExecuteAsync<CoverageReplacementPreviewV1>(proof,
            (_, token) => store.ReadAsync(account, term, page, token), ct);
    }
}
