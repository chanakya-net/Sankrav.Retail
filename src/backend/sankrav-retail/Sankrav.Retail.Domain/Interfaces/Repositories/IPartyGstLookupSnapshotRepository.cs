using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Domain.Interfaces.Repositories;

public interface IPartyGstLookupSnapshotRepository
{
    void Add(PartyGstLookupSnapshot snapshot);
}
