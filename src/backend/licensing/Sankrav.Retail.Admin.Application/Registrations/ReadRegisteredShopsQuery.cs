using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Registrations;

/// <summary>A provider session's registered shop search.</summary>
public sealed record ReadRegisteredShopsQuery(AdminSessionCaller Caller, RegisteredShopRequest? Request)
{
    /// <summary>The caller and the search are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ReadRegisteredShopsQuery);
}
