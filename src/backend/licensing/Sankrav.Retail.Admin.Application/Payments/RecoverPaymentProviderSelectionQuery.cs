using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Payments;

/// <summary>The receipt of the caller's own provider selection saved under <paramref name="Key"/>.</summary>
public sealed record RecoverPaymentProviderSelectionQuery(AdminSessionCaller Caller, Guid Key)
{
    /// <summary>The caller's session is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(RecoverPaymentProviderSelectionQuery);
}
