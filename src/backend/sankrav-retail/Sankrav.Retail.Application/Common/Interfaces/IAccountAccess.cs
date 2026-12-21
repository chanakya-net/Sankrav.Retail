using ErrorOr;

namespace Sankrav.Retail.Application.Common.Interfaces;

public interface IAccountAccess
{
    Task<bool> VerifyRefreshAsync(string hash, CancellationToken ct);
    Task<bool> ValidLockedAsync(Guid sessionId, CancellationToken ct);
    Task<ErrorOr<Success>> ProtectAsync(Guid sessionId, CancellationToken ct);
    Task<bool> LockGrantAsync(Guid sessionId, CancellationToken ct);
    Task<bool> SharesCentralSessionAsync(Domain.Entities.AuthSession prior, Guid replacement, CancellationToken ct);
    Task QueueEndAsync(Guid userId, Guid? sessionId, DateTimeOffset now, CancellationToken ct);
    Task DeliverAsync(CancellationToken ct);
}
