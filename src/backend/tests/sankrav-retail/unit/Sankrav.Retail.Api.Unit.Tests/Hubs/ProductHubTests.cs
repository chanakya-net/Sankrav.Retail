using Sankrav.Retail.Api.Hubs;
using Sankrav.Retail.Api.Services.Realtime;

namespace Sankrav.Retail.Api.Unit.Tests.Hubs;

public class ProductHubTests : RealtimeHubContractTests<ProductHub>
{
    protected override ProductHub CreateHub(RealtimeConnectionGate gate) => new(gate);

    protected override string ExpectedHubName => nameof(ProductHub);
}
