using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Payments;

/// <summary>The caller's own manual payment receipt for an order, saved under <paramref name="Key"/>.</summary>
public sealed record RecoverManualPaymentQuery(AdminSessionCaller Caller, Guid Account, Guid Order, Guid Key)
{
    /// <summary>The caller's session is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(RecoverManualPaymentQuery);
}
