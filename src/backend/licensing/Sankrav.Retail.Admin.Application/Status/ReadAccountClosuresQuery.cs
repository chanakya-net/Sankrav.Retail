using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Status;

/// <summary>A provider's read of one account's closures.</summary>
public sealed record ReadAccountClosuresQuery(AdminSessionCaller Caller, Guid Account)
{
    /// <summary>The caller's session is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ReadAccountClosuresQuery);
}
