using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Coverage;

/// <summary>A provider's read of an account's device permits, optionally for one shop, from the <paramref name="After"/> cursor.</summary>
public sealed record ReadDevicePermitsQuery(AdminSessionCaller Caller, Guid Account, Guid? Shop, string? After)
{
    /// <summary>The caller's session is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ReadDevicePermitsQuery);
}
