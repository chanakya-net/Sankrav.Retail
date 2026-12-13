using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Restrictions;

/// <summary>
/// A preview of releasing the account's suspension <paramref name="Id"/>.
/// </summary>
public sealed record PreviewSuspensionReleaseCommand(AdminSessionCaller Caller, Guid Account, Guid Id)
{
    /// <summary>The caller's session and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(PreviewSuspensionReleaseCommand);
}
