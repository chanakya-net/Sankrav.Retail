using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>
/// A review of the account's coverage-replacement exception <paramref name="ExceptionId"/> before approval.
/// </summary>
public sealed record PreviewCoverageExceptionCommand(AdminSessionCaller Caller, Guid Account, Guid ExceptionId)
{
    /// <summary>The caller's session and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(PreviewCoverageExceptionCommand);
}
