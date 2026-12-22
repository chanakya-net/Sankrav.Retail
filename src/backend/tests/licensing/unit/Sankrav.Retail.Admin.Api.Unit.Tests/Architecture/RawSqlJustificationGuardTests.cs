using Sankrav.Retail.Testing.Persistence;

namespace Sankrav.Retail.Admin.Api.Unit.Tests.Architecture;

public sealed class RawSqlJustificationGuardTests
{
    [Fact]
    public void EverySqlSite_IsJustifiedAndMatchesExactRatchet() => RawSqlGovernance.Verify(
        "licensing", "src/backend/tests/licensing/unit/Sankrav.Retail.Admin.Api.Unit.Tests/Architecture/raw-sql-sites.txt");
}
