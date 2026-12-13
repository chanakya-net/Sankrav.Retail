using Sankrav.Retail.Admin.Application;
using Sankrav.Retail.Admin.Application.Coverage;
using Sankrav.Retail.Admin.Application.Restrictions;
using Sankrav.Retail.Admin.Infrastructure.Restrictions;
using Sankrav.Retail.Admin.Application.Entitlements;
using Sankrav.Retail.Admin.Application.Registrations;
using Sankrav.Retail.Admin.Application.Status;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Security;
using Sankrav.Retail.Shared.Web.Delivery;
using Microsoft.Extensions.DependencyInjection;

namespace Sankrav.Retail.Admin.Infrastructure.Entitlements;

internal static class EntitlementDeliveryRegistration
{
    internal static void AddEntitlementDelivery(this IServiceCollection services)
    {
        services.AddOptions<EntitlementTransportOptions>().BindConfiguration(EntitlementSnapshotsV1.Section);
        services.AddScoped<EntitlementPublisher>();
        services.AddScoped<ISuspensionStore, SuspensionStore>();
        services.AddScoped<IClosureStore, ClosureStore>();
        services.AddScoped<IMerchantClosureValidation, MerchantClosureValidation>();
        services.AddScoped(provider => new ClosureMerchantConsent(
            provider.GetRequiredService<IMerchantClosureValidation>(), provider.GetRequiredService<ApplicationClock>()));
        services.AddScoped(provider => new ClosureProposalViews(
            provider.GetRequiredService<IClosureStore>(), provider.GetRequiredService<ApplicationClock>()));
        services.AddScoped<IEntitlementPublisher>(provider => provider.GetRequiredService<EntitlementPublisher>());
        services.AddSingleton(provider => new LicensingVaultSigningKeys(provider.GetRequiredService<TimeProvider>()));
        services.AddScoped<LicensingEntitlementTransport>();
        services.AddScoped<Registrations.ShopRegistrationInbox>();
        services.AddScoped<IShopRegistrationInbox>(provider => provider.GetRequiredService<Registrations.ShopRegistrationInbox>());
        services.AddScoped<Registrations.RegisteredShopLookup>();
        services.AddScoped<IRegisteredShopLookup>(provider => provider.GetRequiredService<Registrations.RegisteredShopLookup>());
        services.AddScoped<IEntitlementSynchronizationReader, EntitlementSynchronizationReader>();
        services.AddScoped<IDevicePermitObservationReader, DevicePermitObservationReader>();
        services.AddScoped<Billing.CoverageSlotAssignmentStore>();
        services.AddScoped<CoverageSlotConsentAcknowledgements>();
        services.AddScoped<ReplacementConsentAcknowledgements>();
        services.AddScoped<CoverageExceptionAcknowledgements>();
        services.AddScoped<CoverageTransferAcknowledgements>();
        services.AddScoped<CapacityReservationAcknowledgements>();
        services.AddScoped<ReductionReservationAcknowledgements>();
        services.AddScoped(provider => new EntitlementMerchantEvents(
            provider.GetRequiredService<LicensingDbContext>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<EntitlementPublisher>(),
            (provider.GetRequiredService<CapacityReservationAcknowledgements>(),
             provider.GetRequiredService<ReductionReservationAcknowledgements>()),
            (provider.GetRequiredService<CoverageSlotConsentAcknowledgements>(),
             provider.GetRequiredService<ReplacementConsentAcknowledgements>(),
             provider.GetRequiredService<CoverageExceptionAcknowledgements>()),
            (provider.GetRequiredService<Billing.CoverageTransferStore>(),
             provider.GetRequiredService<CoverageTransferAcknowledgements>())));
        services.AddScoped<IEntitlementMerchantEvents>(provider => provider.GetRequiredService<EntitlementMerchantEvents>());
        services.AddScoped(provider => new LeasedHttpOutbox(provider.GetRequiredService<LicensingDbContext>()));
        services.AddScoped<ILeasedHttpDestination, LicensingEntitlementDelivery>();
        LeasedHttpDeliveryPump.Register(services);
    }
}
