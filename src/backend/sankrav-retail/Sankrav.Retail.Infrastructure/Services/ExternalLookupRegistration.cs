using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Infrastructure.Options;
using Sankrav.Retail.Infrastructure.Services.GstLookup;
using Sankrav.Retail.Infrastructure.Services.Hsn;
using Sankrav.Retail.Infrastructure.Services.ProductLookup;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Sankrav.Retail.Infrastructure.Services;

internal static class ExternalLookupRegistration
{
    internal static void AddExternalLookupServices(IServiceCollection services)
    {
        services.AddHttpClient(ExternalProductLookupService.HttpClientName, (sp, client) =>
        {
            var lookupOptions = sp.GetRequiredService<IOptions<ProductLookupOptions>>().Value;
            client.BaseAddress = new Uri(lookupOptions.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(5);
        });
        services.AddSingleton<IExternalProductLookupService, ExternalProductLookupService>();

        services.AddHttpClient("HsnService", (sp, client) =>
        {
            var hsnOptions = sp.GetRequiredService<IOptions<HsnServiceOptions>>().Value;
            client.BaseAddress = new Uri(hsnOptions.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(40);
            client.DefaultRequestHeaders.TryAddWithoutValidation("X-Api-Key", hsnOptions.ApiKey);
        })
        .ConfigurePrimaryHttpMessageHandler(sp =>
        {
            var env = sp.GetRequiredService<IHostEnvironment>();
            var handler = new HttpClientHandler();
            if (env.IsDevelopment())
            {
                handler.ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
            }

            return handler;
        });
        services.AddScoped<IExternalHsnLookupService, ExternalHsnLookupService>();

        ShopGstLookupRegistration.AddShopGstLookup(services);
    }
}
