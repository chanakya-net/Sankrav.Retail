using Microsoft.EntityFrameworkCore;
using Sankrav.Retail.Infrastructure.Data.Functions;

namespace Sankrav.Retail.Infrastructure.Data;

public partial class ApplicationDbContext
{

    [DbFunction("merchant_licence_proof_issuance", "public")]
    internal IQueryable<MerchantLicenceProofIssuanceResult> MerchantLicenceProofIssuance(
        Guid? argument0) => FromExpression(() => MerchantLicenceProofIssuance(argument0));
}
