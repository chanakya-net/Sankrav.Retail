using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>
/// The account's early coverage-replacement exceptions.
/// </summary>
public sealed record ListCoverageExceptionsQuery(AdminSessionCaller Caller, Guid Account)
{
    /// <summary>The caller's session and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ListCoverageExceptionsQuery);
}
