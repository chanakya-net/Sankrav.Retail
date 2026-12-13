using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Catalogue;

/// <summary>A full replacement of a plan draft; <paramref name="Request"/> is null when the body was not readable JSON.</summary>
public sealed record SavePlanDraftCommand(AdminSessionCaller Caller, Guid PlanId, PlanDraftRequest? Request)
{
    /// <summary>The caller's session and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(SavePlanDraftCommand);
}
