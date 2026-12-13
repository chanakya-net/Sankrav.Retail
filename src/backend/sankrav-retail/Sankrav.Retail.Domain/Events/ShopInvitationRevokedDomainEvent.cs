using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record ShopInvitationRevokedDomainEvent(
    Guid ShopId,
    Guid InvitationId,
    ShopRole InvitedRole,
    Guid? ActorUserId,
    ShopRole? ActorRole,
    string Reason) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
