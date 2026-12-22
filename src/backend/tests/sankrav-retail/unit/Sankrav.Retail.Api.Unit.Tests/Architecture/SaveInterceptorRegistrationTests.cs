using System.Diagnostics.Metrics;
using Sankrav.Retail.Application;
using Sankrav.Retail.Application.Common.Audit;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Infrastructure;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Retail.Infrastructure.Data.Interceptors;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using NSubstitute;

namespace Sankrav.Retail.Api.Unit.Tests.Architecture;

public sealed class SaveInterceptorRegistrationTests
{
    [Fact]
    public void MerchantContext_UsesOnlyReviewedSaveInterceptors()
    {
        var services = new ServiceCollection();
        services.AddApplication();
        services.AddSingleton(_ => new Meter(nameof(SaveInterceptorRegistrationTests)));
        services.AddInfrastructure(new ConfigurationBuilder().Build());
        services.AddSingleton(Substitute.For<ICurrentSessionContext>());
        services.AddSingleton(Substitute.For<IAuditContext>());
        services.AddSingleton(_ => NpgsqlDataSource.Create("Host=localhost"));

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var options = context.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>();
        var interceptors = (options?.Interceptors ?? [])
            .OfType<ISaveChangesInterceptor>()
            .Select(interceptor => interceptor.GetType())
            .ToArray();

        Assert.True(
            interceptors.SequenceEqual([typeof(AuditCaptureInterceptor)]),
            "Review save interceptors before updating this list. ApplicationDbContext detects changes once. "
            + "Later writes must use EF entries or explicit tracking because plain property assignments can be lost. "
            + $"Registered save interceptors include {string.Join(", ", interceptors.Select(type => type.FullName))}");
    }
}
