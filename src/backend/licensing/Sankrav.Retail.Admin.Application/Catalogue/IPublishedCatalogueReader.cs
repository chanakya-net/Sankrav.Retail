using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Catalogue;

public interface IPublishedCatalogueReader
{
    Task<IReadOnlyList<PublishedPlanTermsV1>> ListAsync(Guid replayId, Guid? after, int take, bool developmentFixture,
        CancellationToken token);
    Task<PublishedPlanVersionV1?> ReadVersionAsync(Guid replayId, Guid versionId, bool developmentFixture,
        bool selectionEnabled, CancellationToken token);
}
