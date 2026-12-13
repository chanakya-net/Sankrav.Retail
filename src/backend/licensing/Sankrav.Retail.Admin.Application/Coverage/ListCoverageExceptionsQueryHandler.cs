using ErrorOr;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Status;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>An account's early coverage-replacement exceptions, for a live Licensing Manager.</summary>
public sealed class ListCoverageExceptionsQueryHandler(ICoverageReplacementExceptionStore store,
    SubscriptionStatusClocks clocks)
{
    public Task<ErrorOr<AdminCoverageExceptionListV1>> Handle(ListCoverageExceptionsQuery query, CancellationToken ct)
    {
        var (caller, account) = query;
        return store.InAdminTransactionAsync<AdminCoverageExceptionListV1>(async token =>
        {
            if (await CoverageAdminAuthority.LockProviderAndAuthorizeAsync(store, clocks.Session, caller, recentMfa: false, token)
                is { Error: { } denied })
            {
                return denied;
            }

            if (account == Guid.Empty)
            {
                return Errors.Coverage.ExceptionInvalid;
            }

            await store.EnterAdminAsync(caller.AdminId, caller.SessionId, account, token);
            return await store.ListAdminAsync(account, SubscriptionStatusProjection.EvaluationInstant(clocks.Status), token);
        }, ct);
    }
}
