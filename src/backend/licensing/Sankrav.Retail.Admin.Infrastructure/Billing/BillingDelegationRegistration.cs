using Sankrav.Retail.Admin.Infrastructure.Reporting;
using Sankrav.Retail.Admin.Infrastructure.Payments;
using Sankrav.Retail.Admin.Infrastructure.Entitlements;
using Sankrav.Retail.Admin.Application.Billing;
using Sankrav.Retail.Admin.Application.BillingAccounts;
using Sankrav.Retail.Admin.Application.Coverage;
using Sankrav.Retail.Admin.Infrastructure.Grants;
using Sankrav.Retail.Admin.Infrastructure.Notifications;
using Sankrav.Retail.Admin.Infrastructure.Status;
using Sankrav.Retail.Admin.Infrastructure.Trials;
using Sankrav.Retail.Shared.Contracts.V1;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace Sankrav.Retail.Admin.Infrastructure.Billing;

internal static class BillingDelegationRegistration
{
    internal static void AddBillingDelegation(this IServiceCollection services)
    {
        services.AddOptions<MerchantBillingVerificationOptions>().BindConfiguration(MerchantBillingVerificationOptions.Section);
        services.AddOptions<MerchantBillingVerificationOptions>(ShopAffiliationDeliveryV1.Section)
            .BindConfiguration(ShopAffiliationDeliveryV1.Section);
        services.AddSingleton<IShopAffiliationDeliveryVerifier, MerchantBillingDelegationVerifier>();
        services.AddSingleton<IMerchantBillingDelegationVerifier, MerchantBillingDelegationVerifier>();
        services.AddScoped<IBillingDelegationAccess, PostgresBillingDelegationAccess>();
        services.AddScoped<IBillingAccountStore, BillingAccountStore>();
        services.AddScoped<IBillingOwnershipReader, BillingOwnershipReader>();
        services.AddScoped<IShopAffiliationStore, ShopAffiliationStore>();
        services.AddScoped<ICoverageSlotAssignmentStore, CoverageSlotAssignmentStore>();
        services.AddScoped<ICoverageReplacementStore, CoverageReplacementStore>();
        services.AddScoped<ICoverageReplacementExceptionStore, CoverageReplacementExceptionStore>();
        services.AddScoped<CoverageTransferStore>();
        services.AddScoped<ICoverageTransferApprovalStore>(provider => provider.GetRequiredService<CoverageTransferStore>());
        services.AddScoped<ICoverageTransferStore>(provider => provider.GetRequiredService<CoverageTransferStore>());
        services.AddScoped<ICoverageTransferReviewStore>(provider => provider.GetRequiredService<CoverageTransferStore>());
        services.AddScoped<IMerchantCoverageTransferAuthority, MerchantCoverageTransferAuthorityClient>();
        // Registered by a factory so a dispatched handler locates it from the message's scope instead of Wolverine
        // constructing it itself.
        services.AddScoped(provider => new CoverageTransferAuthority(
            provider.GetRequiredService<ICoverageTransferReviewStore>(),
            provider.GetRequiredService<IMerchantCoverageTransferAuthority>(),
            provider.GetRequiredService<TimeProvider>()));
        services.AddScoped<IBillingInvitationStore, BillingInvitationStore>();
        services.AddScoped<BillingInvitationSecrets>();
        services.AddScoped<IBillingOwnershipTransferStore, BillingOwnershipTransferStore>();
        services.AddScoped<IBillingMemberRemovalStore, BillingMemberRemovalStore>();
        services.TryAddScoped<IBillingAccountDelegationAuthority, BillingAccountMembershipAuthority>();
        services.AddSubscriptionStatus();
        services.AddAccessReporting();
        services.AddCheckout();
        services.AddShopTrials();
        services.AddEntitlementDelivery();
        services.AddComplimentaryGrants();
        services.AddLicenseNotifications();
    }
}
