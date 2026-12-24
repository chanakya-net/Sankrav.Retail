using Microsoft.Extensions.Options;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Sankrav.Retail.Application.Features.Auth.Account;
using Microsoft.AspNetCore.DataProtection;
using Sankrav.Retail.Api.Middleware.RateLimiting;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Infrastructure.Account;
using Sankrav.Identity.AspNetCore;
using Sankrav.Identity.Client;

namespace Sankrav.Retail.Api.Account;

internal static class AccountHosting
{
    internal static void AddAccounts(this IServiceCollection services, IConfiguration config, IHostEnvironment environment)
    {
        var section = config.GetRequiredSection("Account");
        var settings = section.Get<AccountSettings>() ?? throw new InvalidOperationException("Account is required.");
        var local = environment.IsDevelopment() || environment.IsEnvironment("Testing");
        if (settings.Assigned && !settings.Valid(local))
        {
            throw new InvalidOperationException("Invalid Retail Account settings.");
        }

        services.AddSingleton(settings);
        services.AddSingleton(new Application.Features.Users.Commands.InviteShopMember.InvitationLifetime(settings.InvitationLifetimeDays));
        var routes = new IdentityWebRoutes(["/login", "/join", "/app-return"], "/login", "/login");
        if (settings.Assigned)
        {
            AddPublisher(services, section, settings, routes);
        }
        else
        {
            services.AddSankravIdentity(section, routes);
            services.AddSingleton<IIdentityCredentialSource, RetailCredentials>();
            services.AddOptions<IdentityClientOptions>()
                .Validate(o => settings.Valid(local) && AccountSettings.ValidClient(o), "Invalid Retail Account registration.")
                .ValidateOnStart();
        }

        var registration = settings.Assigned ? settings.Workload : section["ClientId"];
        var keys = services.AddDataProtection().SetApplicationName($"Sankrav.Retail.{environment.EnvironmentName}.{registration}");
        if (!string.IsNullOrWhiteSpace(settings.KeyDirectory))
        {
            keys.PersistKeysToFileSystem(new DirectoryInfo(settings.KeyDirectory));
        }

        services.AddAntiforgery(o =>
        {
            o.Cookie.Name = "__Host-retail-csrf";
            o.Cookie.Path = "/";
            o.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            o.Cookie.SameSite = SameSiteMode.Strict;
        });
        services.AddSingleton<StatusGate>();
        services.AddScoped<AccountState>();
        services.AddScoped<SessionEvidence>();
        services.AddScoped<IAccountAccess, AccountAccess>();
        services.AddScoped<EvidenceWriter>();
        services.AddScoped<AccountCheck>();
        services.AddScoped<Admission>();
        services.AddScoped<IAccountAdmissionStore, AdmissionStore>();
        services.AddScoped<ProtectionGate>();
        services.AddScoped<AppAttempts>();
        services.AddScoped<AppCorrelation>();
        services.AddScoped<Completion>();
        services.AddScoped<IIdentityAttemptStore, BrowserAttempts>();
        services.AddScoped<IIdentityCompletion, Completion>();
        services.AddScoped<IIdentityFailureCompletion, Completion>();
        services.AddScoped<IIdentityInvitationCompletion, Completion>();
        services.AddScoped<StartLimit>();
        RegisterDelivery(services, section, local);
    }

    private static void AddPublisher(
        IServiceCollection services,
        IConfigurationSection section,
        AccountSettings settings,
        IdentityWebRoutes routes)
    {
        var trust = new IdentityBindingTrust(
            settings.Issuer, settings.Publisher, settings.Workload, [settings.PublicOrigin], settings.ReceiverOrigin)
        {
            CallbackPath = AccountSettings.Callback,
            LogoutReturnPath = AccountSettings.LogoutReturn,
            RequiredMethods = [],
            AllowInvitations = true,
        };
        services.Configure<IdentityClientOptions>(o => o.DeniedKeyIds = section.GetSection("DeniedKeyIds").Get<string[]>() ?? []);
#pragma warning disable CA2000 // The mTLS handler factory retains the workload certificate for the lifetime of the host.
        var certificate = X509Certificate2.CreateFromPemFile(settings.ClientCertificate, settings.ClientPrivateKey);
#pragma warning restore CA2000
        services.AddRuntimeSankravIdentity(trust, certificate, routes);
        services.AddSingleton<AssignedAccount>();

        // Keep the adapter's host and backchannel hint checks for HTTP. Outside a request, select the sole Retail
        // registration once per scope. The package derives options, credential source and all clients from it.
        var selector = services.Single(d => d.ServiceType == typeof(IdentityRuntimeConnection)).ImplementationFactory!;
        services.Replace(ServiceDescriptor.Scoped<IdentityRuntimeConnection>(sp =>
        {
            var current = sp.GetRequiredService<AssignedAccount>().Current ?? throw new IdentityClientException("unavailable");
            if (sp.GetRequiredService<IHttpContextAccessor>().HttpContext is not null && !ReferenceEquals(selector(sp), current))
            {
                throw new IdentityClientException("unavailable");
            }

            return current;
        }));
    }

    private static void RegisterDelivery(IServiceCollection services, IConfiguration section, bool local)
    {
        services.AddScoped<InvitationDelivery>();
        services.AddScoped<AccountEffects>();
        services.AddScoped<AccountInbox>();
        services.AddScoped<IIdentityInbox>(sp => sp.GetRequiredService<AccountInbox>());
        services.AddScoped<AccountMaintenance>();
        services.AddScoped<DeletionReviews>();
        if (!local || !section.GetValue<bool>("DisableWorker"))
        {
            services.AddHostedService<AccountWorker>();
        }
    }
}

internal sealed class StartLimit(
    IAtomicRateLimitStore store, RateLimitKeyHasher keys, TimeProvider clock)
{
    internal async Task<bool> CheckAsync(HttpContext http)
    {
        if (http.RequestServices.GetRequiredService<IOptions<Options.RateLimitingOptions>>().Value.RelaxEndpointPolicies)
        {
            return true;
        }

        var peer = RateBudgetFactory.NormalizeAddress(http.Connection.RemoteIpAddress);
        var budgets = keys.Hash($"ip:{peer}").Select(key => new RateBudget("identity.start", key, 30, 300, 60)).ToList();
        try
        {
            var result = await store.AcquireAsync(budgets, clock.GetUtcNow(), http.RequestAborted);
            if (!result.Allowed)
            {
                http.Response.StatusCode = 429;
                http.Response.Headers.RetryAfter = "60";
            }

            return result.Allowed;
        }
        catch (RateLimitStoreUnavailableException)
        {
            http.Response.StatusCode = 503;
            return false;
        }
    }
}
