using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Catalogue;

/// <summary>
/// A Licensing Manager's retirement of a published plan version; <paramref name="Request"/> is null when the body was
/// not readable JSON.
/// </summary>
public sealed record RetirePlanVersionCommand(AdminSessionCaller Caller, Guid PlanId, Guid VersionId,
    RetirePlanVersion? Request)
{
    /// <summary>The caller's session and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(RetirePlanVersionCommand);
}
