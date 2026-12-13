using ErrorOr;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Status;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>The review of one early coverage-replacement exception before approval, for a live Licensing Manager.</summary>
public sealed class PreviewCoverageExceptionCommandHandler(ICoverageReplacementExceptionStore store,
    SubscriptionStatusClocks clocks)
{
    public Task<ErrorOr<AdminCoverageExceptionPreviewV1>> Handle(PreviewCoverageExceptionCommand command,
        CancellationToken ct)
    {
        var (caller, account, exceptionId) = command;
        return store.InAdminTransactionAsync<AdminCoverageExceptionPreviewV1>(async token =>
        {
            if (await CoverageAdminAuthority.LockProviderAndAuthorizeAsync(store, clocks.Session, caller, recentMfa: false, token)
                is { Error: { } denied })
            {
                return denied;
            }

            if (account == Guid.Empty || exceptionId == Guid.Empty)
            {
                return Errors.Coverage.ExceptionInvalid;
            }

            await store.EnterAdminAsync(caller.AdminId, caller.SessionId, account, token);
            var now = SubscriptionStatusProjection.EvaluationInstant(clocks.Status);
            return await store.PreviewAdminAsync(account, exceptionId, now, token);
        }, ct);
    }
}
