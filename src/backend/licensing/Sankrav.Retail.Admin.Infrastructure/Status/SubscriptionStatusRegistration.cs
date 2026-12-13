using Sankrav.Retail.Admin.Application.Subscriptions;
using Sankrav.Retail.Admin.Infrastructure.Subscriptions;
using Sankrav.Retail.Admin.Application.Status;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Sankrav.Retail.Admin.Infrastructure.Status;

internal static class SubscriptionStatusRegistration
{
    /// <summary>
    /// The clock status evaluations read once per response. It is the application clock; only a test host
    /// replaces this keyed registration to evaluate a fixed instant. No endpoint can change it.
    /// </summary>
    internal const string ClockKey = "subscription-status";

    internal static void AddSubscriptionStatus(this IServiceCollection services)
    {
        services.TryAddKeyedSingleton<TimeProvider>(ClockKey, (provider, _) => provider.GetRequiredService<TimeProvider>());
        services.AddScoped<ISubscriptionStatusStore, SubscriptionStatusStore>();
        services.AddScoped<SubscriptionAccessFactsReader>();
        services.AddScoped<ISubscriptionAccessFactsReader>(provider => provider.GetRequiredService<SubscriptionAccessFactsReader>());
        services.AddScoped<IScheduledSubscriptionChangeStore, ScheduledSubscriptionChangeStore>();
        services.AddScoped(provider => new SubscriptionCancellationDetails(
            provider.GetRequiredService<IScheduledSubscriptionChangeStore>(), provider.GetRequiredKeyedService<TimeProvider>(ClockKey)));
        // Wolverine builds dispatched handlers itself from their constructor; this is how they get the right clocks.
        services.AddScoped(provider => new SubscriptionStatusClocks(
            provider.GetRequiredKeyedService<TimeProvider>(ClockKey), provider.GetRequiredService<TimeProvider>()));
    }
}
