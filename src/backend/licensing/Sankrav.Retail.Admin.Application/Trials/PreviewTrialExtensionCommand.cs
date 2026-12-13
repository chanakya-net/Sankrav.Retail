using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Trials;

/// <summary>
/// A preview of extending a shop's trial; <paramref name="Draft"/> is null when the body was not readable JSON.
/// </summary>
public sealed record PreviewTrialExtensionCommand(AdminSessionCaller Caller, Guid Account, Guid Shop, TrialExtensionDraftV1? Draft)
{
    /// <summary>The caller's session and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(PreviewTrialExtensionCommand);
}
