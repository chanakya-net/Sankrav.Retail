using Sankrav.Retail.Testing.Persistence;

namespace Sankrav.Retail.Admin.Api.Unit.Tests.Architecture;

public sealed class RawSqlJustificationGuardTests
{
    [Fact]
    public void EverySqlSite_IsJustifiedAndMatchesExactRatchet() => RawSqlGovernance.Verify(
        "licensing", "tests/backend/licensing/unit/Sankrav.Retail.Admin.Api.Unit.Tests/Architecture/raw-sql-sites.txt");
}
