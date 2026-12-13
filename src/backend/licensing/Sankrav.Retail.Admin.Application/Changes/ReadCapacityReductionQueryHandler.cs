using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Changes;

/// <summary>Reads the term's active scheduled reduction under the verified delegation.</summary>
public sealed class ReadCapacityReductionQueryHandler(IBillingDelegationAccess access, IScheduledCapacityReductionStore store)
{
    public Task<ErrorOr<ScheduledCapacityReductionV1>> Handle(ReadCapacityReductionQuery message, CancellationToken ct)
    {
        var (proof, account, term) = message;
        return access.ExecuteAsync<ScheduledCapacityReductionV1>(proof, async (_, token) =>
            await store.FindActiveScheduleAsync(account, term, token) is { } active
                ? active.Schedule : Errors.Billing.CapacityReductionNotFound, ct);
    }
}
