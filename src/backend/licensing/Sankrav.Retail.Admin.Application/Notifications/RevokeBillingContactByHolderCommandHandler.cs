using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.BillingAccounts;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Status;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Notifications;

/// <summary>
/// Revokes a billing contact on behalf of its signed-in holder, under a verified delegation.
/// </summary>
public sealed class RevokeBillingContactByHolderCommandHandler(
    IBillingDelegationAccess access,
    IBillingContactStore store,
    SubscriptionStatusClocks clocks)
{
    public Task<ErrorOr<BillingContactV1>> Handle(RevokeBillingContactByHolderCommand message, CancellationToken ct)
    {
        var (delegation, contactId, request) = message;
        if (delegation.AccountId is not null
            || delegation.Action != LicenseNoticesV1.ContactSelfRevoke
            || contactId == Guid.Empty)
        {
            return Task.FromResult<ErrorOr<BillingContactV1>>(Errors.Billing.DelegationInvalid);
        }

        if (request.OperationKey == Guid.Empty)
        {
            return Task.FromResult<ErrorOr<BillingContactV1>>(Errors.Notifications.ContactInvalid);
        }

        return access.ExecuteAsync(
            delegation,
            (scope, token) => store.RevokeByHolderAsync(
                scope.ActorId,
                contactId,
                request.OperationKey,
                BillingAccountRules.StorageInstant(clocks.Status.GetUtcNow()),
                token),
            ct);
    }
}
