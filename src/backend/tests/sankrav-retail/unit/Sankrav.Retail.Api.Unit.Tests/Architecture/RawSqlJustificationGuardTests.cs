using Sankrav.Retail.Testing.Persistence;

namespace Sankrav.Retail.Api.Unit.Tests.Architecture;

public sealed class RawSqlJustificationGuardTests
{
    [Fact]
    public void EverySqlSite_IsJustifiedAndMatchesExactRatchet() => RawSqlGovernance.Verify(
        "sankrav-retail", "src/backend/tests/sankrav-retail/unit/Sankrav.Retail.Api.Unit.Tests/Architecture/raw-sql-sites.txt");

    [Fact]
    public void SharedSqlSites_AreJustifiedAndMatchExactRatchet() => RawSqlGovernance.Verify(
        "shared", "src/backend/tests/shared/raw-sql-sites.txt");
}
