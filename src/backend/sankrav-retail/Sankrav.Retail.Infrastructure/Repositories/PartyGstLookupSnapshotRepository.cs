using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Data;

namespace Sankrav.Retail.Infrastructure.Repositories;

internal sealed class PartyGstLookupSnapshotRepository(ApplicationDbContext db) : IPartyGstLookupSnapshotRepository
{
    public void Add(PartyGstLookupSnapshot snapshot) => db.PartyGstLookupSnapshots.Add(snapshot);
}
