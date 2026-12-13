using System.Data;
using ErrorOr;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.Billing;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using LicenceErrors = Sankrav.Retail.Application.Common.Errors.Errors.Licence;

namespace Sankrav.Retail.Infrastructure.Licensing;

internal sealed class ShopTradingAuthorityReader(ApplicationDbContext db, ILiveSessionAuthority authority, IShopLicenceFence fence)
    : IShopTradingAuthorityReader
{
    public async Task<ErrorOr<ShopTradingAuthorityV1>> ReadAsync(SessionClaims session, Guid shopId, CancellationToken ct)
    {
        if (shopId == Guid.Empty || session.ActiveShopId != shopId)
        {
            return MerchantSubscriptionStatusErrors.ShopScope;
        }

        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
            if (!await authority.IsValidAsync(session, ct))
            {
                return MerchantBillingErrors.SessionInvalid;
            }

            var result = await fence.EnterAsync(shopId, LicenceAction.NewTrading, ct);
            if (result.IsError)
            {
                return result.Errors;
            }

            if (!await authority.IsValidAsync(session, ct))
            {
                return MerchantBillingErrors.SessionInvalid;
            }

            var decision = result.Value.Decision;
            await transaction.CommitAsync(ct);
            return decision is { Outcome: LicenceOutcome.Allowed, AuthorityVerifiedAt: { } verified, ValidUntil: { } until }
                ? new ShopTradingAuthorityV1(1, shopId, verified, until, decision.Enforced)
                : WithEnforcement(decision.Denial ?? LicenceErrors.VerificationUnavailable, decision.Enforced);
        }
        catch (Exception error) when (error is NpgsqlException or TimeoutException)
        {
            ct.ThrowIfCancellationRequested();
            return LicenceErrors.VerificationUnavailable;
        }
    }

    private static Error WithEnforcement(Error error, bool enforced) =>
        Error.Custom(error.NumericType, error.Code, error.Description, new() { ["enforced"] = enforced });
}
