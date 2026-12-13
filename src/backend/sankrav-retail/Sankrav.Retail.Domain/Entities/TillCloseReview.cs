using ErrorOr;
using Sankrav.Retail.Domain.Common;
using Sankrav.Retail.Domain.Events;

namespace Sankrav.Retail.Domain.Entities;

public sealed class TillCloseReview : BaseEntity
{
    public Guid ShopId { get; private set; }
    public Guid SessionId { get; private set; }
    public Guid CloseId { get; private set; }
    public Guid ReviewedBy { get; private set; }
    public DateTimeOffset ReviewedAt { get; private set; }
    public string Reason { get; private set; } = string.Empty;
    private TillCloseReview() { }
#pragma warning disable CA1062 // An explicit null guard on close would change exception behavior.
    public static ErrorOr<TillCloseReview> Record(TillClose close, Guid actorId, DateTimeOffset now, string reason)
    {
        if (actorId == Guid.Empty || now < close.ClosedAt || string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 500)
        {
            return Error.Validation("Till.ReviewInvalid", "A reviewer and reason are required after the count.");
        }

        var trimmedReason = reason.Trim();
        var review = new TillCloseReview
        {
            ShopId = close.ShopId,
            SessionId = close.SessionId,
            CloseId = close.Id,
            ReviewedBy = actorId,
            ReviewedAt = now,
            Reason = trimmedReason,
        };
        review.AddDomainEvent(new TillCloseReviewedDomainEvent(
            review.ShopId,
            review.SessionId,
            review.CloseId,
            review.Id,
            close.Variance,
            trimmedReason));
        return review;
    }
#pragma warning restore CA1062
}
