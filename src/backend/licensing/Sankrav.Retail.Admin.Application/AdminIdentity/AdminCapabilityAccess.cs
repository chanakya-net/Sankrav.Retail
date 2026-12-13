using ErrorOr;
using Sankrav.Retail.Admin.Application.Audit;
using Sankrav.Retail.Admin.Application.Common.Errors;
using Sankrav.Retail.Admin.Domain.Entities;

namespace Sankrav.Retail.Admin.Application.AdminIdentities;

/// <summary>
/// What listing and changing administrator capabilities share: the live Platform Owner check, the audited refusal and
/// the row a caller sees.
/// </summary>
internal static class AdminCapabilityAccess
{
    internal static (Error Error, AuditReason Reason)? CheckAuthority(
        AdminSessionCaller caller, AdminIdentity? actor, AdminSession? session, DateTimeOffset now)
    {
        if (session is null || now >= caller.AccessExpiresAt || !session.IsLiveAt(now)
            || actor is not { DeactivatedAt: null, MfaEnrolledAt: not null })
        {
            return (Errors.Admin.SessionEnded, AuditReason.ScopeUnavailable);
        }

        if (!actor.IsPlatformOwner)
        {
            return (Errors.Admin.CapabilityAccessDenied, AuditReason.CapabilityRequired);
        }

        return null;
    }

    internal static Error Deny(IAdminCapabilitiesStore store, AuditEvidenceFactory audit, AdminSessionCaller caller,
        DateTimeOffset now, (Error Error, AuditReason Reason) refusal)
    {
        store.Add(audit.Create(BootstrapAuditAction.AdminCapabilitiesDenied, now, AuditActor.Administrator,
            refusal.Reason, caller.AdminId));
        return refusal.Error;
    }

    internal static AdminCapabilitiesRow ToRow(AdminIdentity admin, Guid actorId) => new(admin.Id, admin.Email,
        admin.Version, AdminCapabilityNames.ToNames(admin.Capabilities), admin.MfaEnrolledAt is not null,
        admin.DeactivatedAt is not null, admin.Id == actorId);
}
