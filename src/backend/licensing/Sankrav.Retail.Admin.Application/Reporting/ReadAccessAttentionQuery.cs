using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Reporting;

/// <summary>A provider's page of access and delivery attention items; the filters are still unparsed text.</summary>
public sealed record ReadAccessAttentionQuery(AdminSessionCaller Caller, AccessAttentionRequest Request)
{
    /// <summary>The caller's session is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ReadAccessAttentionQuery);
}
