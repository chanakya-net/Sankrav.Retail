using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record ShopInvitationAcceptedDomainEvent(
    Guid ShopId,
    Guid InvitationId,
    Guid AcceptedByUserId,
    Guid? MembershipId,
    ShopRole Role,
    ShopRole ActorRole,
    bool ViaOnboarding,
    bool Reinstated) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
