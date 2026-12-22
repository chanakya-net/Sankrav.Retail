using Sankrav.Retail.Api.Hubs;
using Sankrav.Retail.Api.Services.Realtime;

namespace Sankrav.Retail.Api.Unit.Tests.Hubs;

public class ShopUpdatesHubTests : RealtimeHubContractTests<ShopUpdatesHub>
{
    protected override ShopUpdatesHub CreateHub(RealtimeConnectionGate gate) => new(gate);

    protected override string ExpectedHubName => nameof(ShopUpdatesHub);
}
