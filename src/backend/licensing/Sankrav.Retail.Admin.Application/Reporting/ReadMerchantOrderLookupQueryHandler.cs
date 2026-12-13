using ErrorOr;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.BillingAccounts;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Reporting;

/// <summary>
/// The merchant's order history lookup, inside the verified delegation; only the delegated actor's live membership of
/// the account lets it read.
/// </summary>
public sealed class ReadMerchantOrderLookupQueryHandler(IBillingDelegationAccess delegation, IBillingAccountStore accounts,
    IBillingLookupReader reader, ReportingCursors cursors, BillingLookupClock clock)
{
    public Task<ErrorOr<BillingLookupPageV1>> Handle(ReadMerchantOrderLookupQuery query, CancellationToken ct)
    {
        var (proof, input) = query;
        return delegation.ExecuteAsync<BillingLookupPageV1>(proof, async (_, token) =>
        {
            if (input.SessionId == Guid.Empty || input.Request is not { Purpose: null or "history" } ||
                proof.AccountId is not { } account)
            {
                return Errors.Billing.CheckoutInvalid;
            }

            var membership = await accounts.FindAsync(account, proof.ActorId, token);
            if (membership is null)
            {
                return Errors.Billing.CheckoutNotFound;
            }

            var scope = new BillingLookupScope("orders", "history", account, proof.ActorId, input.SessionId, false,
                (int)membership.Role);
            return await BillingLookupPages.ReadAsync(reader, cursors.Protector, clock, scope, input.Request, token);
        }, ct);
    }
}
