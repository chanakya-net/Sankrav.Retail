using Sankrav.Retail.Domain.Entities;
namespace Sankrav.Retail.Domain.Interfaces.Repositories;

public interface IBatchExpiryRevisionRepository
{
    Task AddAsync(BatchExpiryRevision revision, CancellationToken ct);
}
