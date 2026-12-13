using Sankrav.Retail.Shared.Web.Persistence;
using Sankrav.Retail.Admin.Infrastructure.Billing;
using Sankrav.Retail.Admin.Application.AdminIdentities;
using Sankrav.Retail.Admin.Application.Audit;
using Sankrav.Retail.Admin.Application.Catalogue;
using Sankrav.Retail.Admin.Infrastructure.Catalogue;
using Sankrav.Retail.Admin.Infrastructure.Audit;
using Sankrav.Retail.Admin.Application.Bootstrap;
using Sankrav.Retail.Admin.Infrastructure.AdminIdentities;
using Sankrav.Retail.Admin.Infrastructure.Bootstrap;
using Sankrav.Retail.Admin.Infrastructure.AdminIdentities.Mfa;
using Sankrav.Retail.Admin.Infrastructure.Data;
using Sankrav.Retail.Admin.Infrastructure.Options;
using Sankrav.Retail.Shared.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Sankrav.Retail.Admin.Infrastructure;

public static class DependencyInjection
{
#pragma warning disable CA1062 // An explicit null guard on configuration would change exception behavior.
    public static IServiceCollection AddLicensingInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LicensingDatabaseOptions>()
            .Bind(configuration.GetSection(LicensingDatabaseOptions.SectionName))
            .Validate(settings => settings.IsValid(), "LicensingDatabase settings are missing or invalid.")
            .ValidateOnStart();
        services.AddDatabaseLockTimeouts(configuration);

        services.AddSingleton(provider =>
            LicensingDataSourceFactory.Create(provider.GetRequiredService<IOptions<LicensingDatabaseOptions>>().Value));
        services.AddDbContext<LicensingDbContext>((provider, options) => options
            .UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>(),
                npgsql => npgsql.MigrationsAssembly(typeof(LicensingDbContext).Assembly.GetName().Name))
            .UseSnakeCaseNamingConvention());
        services.AddSingleton<LicensingDatabaseReadiness>();
        services.AddHostedService<BillingChangeHintRelay>();
        services.AddBillingDelegation();
        services.AddSingleton<IBootstrapRateBudget, PostgresBootstrapRateBudget>();
        services.AddOptions<AdminMailOptions>().Bind(configuration.GetSection(AdminMailOptions.SectionName));
        services.AddOptions<AdminMfaOptions>().Bind(configuration.GetSection("AdminMfa"))
            .Validate(options => options.IsValid(), "Admin MFA key ring is invalid.").ValidateOnStart();
        services.AddSingleton<AdminMfaKeys>();
        services.AddScoped<IAdminSignInBudget, PostgresAdminSignInBudget>();
        services.AddScoped<IAdminSessionStore, AdminSessionStore>();
        services.AddScoped<AdminRefreshCredentialService>();
        services.AddScoped<IAdminRefreshCredentials>(provider => provider.GetRequiredService<AdminRefreshCredentialService>());
        services.AddScoped<AdminMfaStore>();
        services.AddScoped<IAdminMfaEnrollment, AdminMfaEnrollmentService>();
        services.AddScoped<IAdminMfaVerifier, AdminMfaVerifier>();
        services.AddScoped<IAdminRecoveryStore, AdminRecoveryStore>();
        services.AddScoped<IAdminCapabilitiesStore, AdminCapabilitiesStore>();
        services.AddScoped<ICatalogueDraftStore, CatalogueDraftStore>();
        services.AddScoped<ICataloguePublicationStore, CataloguePublicationStore>();
        services.AddScoped<ICatalogueHistoryStore, CatalogueHistoryStore>();
        services.AddScoped<BillingChangeStampReader>();
        services.AddScoped<IBillingChangeStampReader>(provider => provider.GetRequiredService<BillingChangeStampReader>());
        services.AddScoped<IPublishedCatalogueReader, PublishedCatalogueReader>();
        services.AddOptions<CataloguePublicationOptions>().Bind(configuration.GetSection("CataloguePublication"));
        services.AddScoped<ICataloguePublicationApproval, CataloguePublicationApproval>();
        return services.AddBootstrapPersistence();
    }
#pragma warning restore CA1062

    public static IServiceCollection AddBootstrapPersistence(this IServiceCollection services)
    {
        services.AddScoped<IAdminAuditStore, AdminAuditStore>();
        services.AddScoped<IBootstrapStore, BootstrapStore>();
        // The CLI and API share invitation persistence and mail services. Without a bound AdminMail section
        // the mailer stays unusable (fail closed).
        services.AddScoped<IAdminInvitationStore, AdminInvitationStore>();
        services.AddSingleton<IAdminInvitationMailer, SmtpAdminInvitationMailer>();
        services.AddSingleton<IBootstrapSecrets, BootstrapSecrets>();
        services.AddSingleton<IPasswordHashing, BcryptPasswordHashing>();
        services.AddSingleton<OpaqueTokenPrimitives>();
        return services;
    }
}
