using ErrorOr;
using Sankrav.Retail.Admin.Application.AdminIdentities;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Application.Status;
using Sankrav.Retail.Admin.Domain.Entities;

namespace Sankrav.Retail.Admin.Application.Restrictions;

/// <summary>
/// Live authority for suspensions, re-read under lock: an active, MFA-enrolled administrator on a live session who is a
/// Security Administrator, or Support for reads; recent MFA where the step asks for it. Answers the session's MFA time.
/// </summary>
internal static class SuspensionAuthority
{
    internal static async Task<ErrorOr<DateTimeOffset>> LockProviderAndAuthorizeAsync(
        ISubscriptionStatusStore transactions,
        TimeProvider sessionClock,
        AdminSessionCaller caller,
        bool write,
        bool recentMfa,
        CancellationToken ct)
    {
        var (actor, session) = await transactions.LockProviderAsync(caller, ct);
        var now = sessionClock.GetUtcNow();
        if (session is null || now >= caller.AccessExpiresAt || !session.IsLiveAt(now) ||
            actor is not { DeactivatedAt: null, MfaEnrolledAt: not null })
        {
            return Errors.Admin.SessionEnded;
        }

        if (!actor.Capabilities.HasFlag(AdminCapability.SecurityAdministrator) &&
            (write || !actor.Capabilities.HasFlag(AdminCapability.Support)))
        {
            return Errors.Suspension.AccessDenied;
        }

        if (recentMfa && !new ProviderActor(caller.AdminId, session.MfaVerifiedAt).HasRecentMfa(now))
        {
            return Errors.Suspension.RecentMfaRequired;
        }

        return session.MfaVerifiedAt;
    }
}
