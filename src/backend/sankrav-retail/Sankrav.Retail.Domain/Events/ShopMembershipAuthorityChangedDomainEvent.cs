using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Domain.Events;

public sealed record ShopMembershipAuthorityChangedDomainEvent(
    Guid ShopId,
    Guid MembershipId,
    Guid TargetUserId,
    ShopRole PreviousRole,
    ShopRole NewRole,
    MembershipStatus PreviousStatus,
    MembershipStatus NewStatus,
    long AuthorityVersion,
    Guid ActorUserId,
    ShopRole ActorRole) : IAuditOnlyDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTimeOffset OccurredOn { get; } = DateTimeOffset.UtcNow;
}
