using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Interfaces;

namespace Sankrav.Retail.Application.Common.Security;

/// <summary>
/// Owner authority needs two-step proof whichever shop it is used on. Request authentication asks for
/// it only when the active shop is owned, so a handler that takes a target shop asks here, under its
/// locks. A session that ended since the request was authenticated is refused as well.
/// </summary>
internal static class OwnerProof
{
    internal static async Task<Error?> OwnerProofDenialAsync(
        this ILiveSessionAuthority sessions,
        SessionClaims? session,
        Guid actorUserId,
        CancellationToken ct)
    {
        if (session is null || session.UserId != actorUserId || !await sessions.IsValidAsync(session, ct))
        {
            return Errors.Errors.Auth.SessionInvalidated;
        }

        return await sessions.HasStrongProofAsync(session, ct) ? null : Errors.Errors.Account.SecondFactorNeeded;
    }
}
