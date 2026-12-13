using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Sankrav.Retail.Infrastructure.Services.GstCataloguePreparation;

internal static class GstCataloguePreparationRegistration
{
    internal static IServiceCollection AddGstCataloguePreparation(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<GstCatalogueScanOptions>()
            .Bind(configuration.GetSection(GstCatalogueScanOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped<IGstCataloguePreparationRepository, GstCataloguePreparationRepository>();
        services.AddSingleton<IGstCatalogueScanSignal, GstCatalogueScanSignal>();
        services.AddScoped<GstCatalogueLookupClient>();
        services.AddScoped<GstCatalogueScanClaimer>();
        services.AddScoped<GstCatalogueScanRunner>();
        services.AddHostedService<GstCatalogueScanWorker>();
        return services;
    }
}
