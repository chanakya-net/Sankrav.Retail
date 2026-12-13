using ErrorOr;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Status;

namespace Sankrav.Retail.Admin.Application.Grants;

/// <summary>The caller's own complimentary grant recorded under an operation key, for a Licensing Manager with recent MFA.</summary>
public sealed class RecoverComplimentaryGrantQueryHandler(IComplimentaryGrantStore store, SubscriptionStatusClocks clocks)
{
    public Task<ErrorOr<ComplimentaryGrantResultV1>> Handle(RecoverComplimentaryGrantQuery query, CancellationToken ct)
    {
        var (caller, account, operationKey) = query;
        return store.InTransactionAsync<ComplimentaryGrantResultV1>(async token =>
        {
            if (await ComplimentaryGrantAuthority.LockProviderAndAuthorizeAsync(store, clocks.Session, caller, recentMfa: true, token)
                is { } denied)
            {
                return denied;
            }

            if (account == Guid.Empty || operationKey == Guid.Empty)
            {
                return Errors.Grant.OperationNotFound;
            }

            await store.EnterAsync(caller.AdminId, account, token);
            var previous = await store.ReadAsync(account, operationKey, token);
            return previous is not null && previous.AdminId == caller.AdminId
                ? ComplimentaryGrantSource.Result(previous) : Errors.Grant.OperationNotFound;
        }, ct);
    }
}
