using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Domain.Interfaces.Repositories;

public interface IGstInwardLineRepository
{
    Task AddRangeAsync(IReadOnlyList<GstInwardLine> rows, CancellationToken ct);

    Task<IReadOnlyList<GstInwardLine>> GetOriginalsAsync(Guid shopId, Guid billId, CancellationToken ct);
}
