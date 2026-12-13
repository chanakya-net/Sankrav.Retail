using Sankrav.Retail.Testing.Persistence;

namespace Sankrav.Retail.Api.Unit.Tests.Architecture;

public sealed class RawSqlJustificationGuardTests
{
    [Fact]
    public void EverySqlSite_IsJustifiedAndMatchesExactRatchet() => RawSqlGovernance.Verify(
        "sankrav-retail", "tests/backend/sankrav-retail/unit/Sankrav.Retail.Api.Unit.Tests/Architecture/raw-sql-sites.txt");

    [Fact]
    public void SharedSqlSites_AreJustifiedAndMatchExactRatchet() => RawSqlGovernance.Verify(
        "shared", "tests/backend/shared/raw-sql-sites.txt");
}
