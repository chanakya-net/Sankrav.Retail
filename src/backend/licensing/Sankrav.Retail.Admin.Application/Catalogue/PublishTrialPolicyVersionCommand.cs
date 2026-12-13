using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Catalogue;

/// <summary>The confirmed publication of a previewed trial policy draft, with its one-time code.</summary>
public sealed record PublishTrialPolicyVersionCommand(AdminSessionCaller Caller, Guid VersionId, ConfirmCataloguePublication? Request)
{
    /// <summary>The caller's session and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(PublishTrialPolicyVersionCommand);
}
