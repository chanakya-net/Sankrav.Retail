using ErrorOr;
using Sankrav.Retail.Application.Features.OfflineSalesSnapshot.DTOs;

namespace Sankrav.Retail.Application.Common.Interfaces;

public interface IOfflineSalesSnapshotStreamingService
{
    Task<ErrorOr<Success>> ValidateAccessAsync(
        Guid userId,
        Guid activeShopId,
        CancellationToken cancellationToken);

    IAsyncEnumerable<IOfflineSalesSnapshotStreamRecord> StreamAsync(
        Guid activeShopId,
        Guid snapshotId,
        DateTimeOffset startedAt,
        CancellationToken cancellationToken);
}

