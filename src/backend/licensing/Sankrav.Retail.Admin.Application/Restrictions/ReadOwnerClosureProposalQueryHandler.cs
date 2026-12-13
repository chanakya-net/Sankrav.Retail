using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Restrictions;

/// <summary>A shop owner's view of the live account closure proposal that names the shop under the owner's affiliation.</summary>
public sealed class ReadOwnerClosureProposalQueryHandler(IBillingDelegationAccess access, ClosureProposalViews views)
{
    public Task<ErrorOr<OwnerClosureProposalV1>> Handle(ReadOwnerClosureProposalQuery message, CancellationToken ct)
    {
        var (proof, account, shop, affiliation) = message;
        return access.ExecuteAsync<OwnerClosureProposalV1>(proof, async (scope, token) =>
        {
            if (account == Guid.Empty || shop == Guid.Empty || affiliation == Guid.Empty)
            {
                return Errors.Closure.ProposalUnavailable;
            }

            await scope.UseAccountAsync(account, token);
            return await views.ReadOwnerProposalAsync(account, shop, affiliation, null, token);
        }, ct);
    }
}
