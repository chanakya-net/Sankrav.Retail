using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Shared.Contracts.V1;

namespace Sankrav.Retail.Admin.Application.Reporting;

/// <summary>A merchant's page of its order history, under the verified delegation <paramref name="Proof"/>.</summary>
public sealed record ReadMerchantOrderLookupQuery(VerifiedBillingDelegation Proof, MerchantOrderLookupV1 Input)
{
    /// <summary>The proof and the request are never printed: a dispatched message can reach a log through its text.</summary>
    public override string ToString() => nameof(ReadMerchantOrderLookupQuery);
}
