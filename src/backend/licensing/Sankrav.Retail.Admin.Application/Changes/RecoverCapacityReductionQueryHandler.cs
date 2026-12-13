using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Changes;

/// <summary>Recovers the caller's scheduled reduction by its operation key under the verified delegation.</summary>
public sealed class RecoverCapacityReductionQueryHandler(IBillingDelegationAccess access, IScheduledCapacityReductionStore store)
{
    public Task<ErrorOr<ScheduledCapacityReductionV1>> Handle(RecoverCapacityReductionQuery message, CancellationToken ct)
    {
        var (proof, account, term, operationKey) = message;
        return access.ExecuteAsync<ScheduledCapacityReductionV1>(proof, async (_, token) =>
            await store.FindScheduleByOperationAsync(account, operationKey, token) is { } stored &&
            stored.ActorId == proof.ActorId && stored.Schedule.TermId == term
                ? stored.Schedule : Errors.Billing.CapacityReductionNotFound, ct);
    }
}
