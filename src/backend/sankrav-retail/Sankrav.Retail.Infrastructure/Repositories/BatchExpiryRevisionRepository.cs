using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;
namespace Sankrav.Retail.Infrastructure.Repositories;

public sealed class BatchExpiryRevisionRepository(ApplicationDbContext db) : IBatchExpiryRevisionRepository
{
    public async Task AddAsync(
        BatchExpiryRevision revision,
        CancellationToken ct) => await db.Set<BatchExpiryRevision>().AddAsync(revision, ct);
}
