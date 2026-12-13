using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record ShopMemberInvitedDomainEvent(
    Guid ShopId,
    Guid InvitationId,
    ShopRole InvitedRole,
    Guid ActorUserId,
    ShopRole? ActorRole,
    DateTimeOffset ExpiresAt,
    bool ProvisionsPendingAccount) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
