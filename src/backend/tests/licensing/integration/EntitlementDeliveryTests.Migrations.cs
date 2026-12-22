using Microsoft.EntityFrameworkCore;
using static Sankrav.Retail.Admin.Integration.Tests.AccessStatusFixture;

namespace Sankrav.Retail.Admin.Integration.Tests;

public sealed partial class EntitlementDeliveryTests
{
    private static async Task AssertRetainedMigrationsAsync(EntitlementDeliveryFixture fixture)
    {
        await using var licensing = fixture.Hosts.Fixture.OpenMigrationContext();
        await using var merchant = MerchantDb(fixture.Hosts);
        Assert.Empty(await licensing.Database.GetPendingMigrationsAsync());
        Assert.Empty(await merchant.Database.GetPendingMigrationsAsync());
    }
}
