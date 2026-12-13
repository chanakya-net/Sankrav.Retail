using Sankrav.Retail.Admin.Application.Billing;

namespace Sankrav.Retail.Admin.Application.Payments;

/// <summary>The document of the provider confirmation <paramref name="Id"/> of <paramref name="Order"/>.</summary>
public sealed record ReadCheckoutPaymentConfirmationDocumentQuery(VerifiedBillingDelegation Proof, Guid Account, Guid Order, Guid Id)
{
    /// <summary>The proof is never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ReadCheckoutPaymentConfirmationDocumentQuery);
}
