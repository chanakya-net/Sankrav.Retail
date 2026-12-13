using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Domain.ValueObjects;
using Sankrav.Retail.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class RefreshTokenRepository(ApplicationDbContext context)
    : RepositoryBase<RefreshToken>(context), IRefreshTokenRepository
{
    public Task<RefreshTokenOwner?> FindOwnerByHashAsync(string tokenHash, CancellationToken ct) =>
        DbSet
            .AsNoTracking()
            .Where(x => x.TokenHash == tokenHash)
            .Select(x => new RefreshTokenOwner(x.Id, x.UserId, x.AuthSessionId))
            .FirstOrDefaultAsync(ct);

    public Task<RefreshToken?> LockAsync(Guid tokenId, CancellationToken ct) =>
        Context.LockTrackedAsync(
            DbSet.Where(row => row.Id == tokenId).ForUpdate(),
            tokenId,
            ct);
}
