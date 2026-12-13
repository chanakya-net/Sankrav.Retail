using Sankrav.Retail.Admin.Domain.Entities;

namespace Sankrav.Retail.Admin.Application.Audit;

public sealed class AuditEvidenceFactory
{
    private readonly Guid _correlationId = Guid.NewGuid();

#pragma warning disable IB1004 // Preserve the existing call contract and argument order.
    public ProviderAuditEvent Create(BootstrapAuditAction action, DateTimeOffset at, AuditActor actor,
        AuditReason reason, Guid? actorId = null, Guid? invitationId = null,
        AuditReference? before = null, AuditReference? after = null) =>
#pragma warning restore IB1004
        new(action, at, _correlationId, actor, reason, actorId, invitationId, before, after);
}
