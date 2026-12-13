using Sankrav.Retail.Admin.Application.Trials;

namespace Sankrav.Retail.Admin.Infrastructure.Billing;

public interface ITrialDeliveryVerifier
{
    TrialDeliveryProof? VerifyTrialDelivery(string token);
}
