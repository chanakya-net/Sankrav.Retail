using ErrorOr;
using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Application.Features.Tills;

public interface ITillSessionPolicy
{
    Task<bool> IsEnabledAsync(Guid shopId, CancellationToken ct = default);
    bool MixedTenderEnabled { get; }
    Task<ErrorOr<Success>> AuthorizeAsync(
        Guid shopId,
        Guid actorId,
        Guid cashierId,
        string? overrideReason,
        CancellationToken ct = default);
    ErrorOr<Success> ValidateTradingDate(TillSession session, DateOnly sourceDate, DateOnly today);
}
