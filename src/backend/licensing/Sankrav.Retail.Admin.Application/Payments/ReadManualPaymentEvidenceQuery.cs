using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Payments;

/// <summary>The protected reference and evidence recorded with one manual payment receipt of an order.</summary>
public sealed record ReadManualPaymentEvidenceQuery(AdminSessionCaller Caller, Guid Account, Guid Order, Guid Receipt)
{
    /// <summary>The caller's session is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ReadManualPaymentEvidenceQuery);
}
