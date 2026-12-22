using Sankrav.Retail.Tests.Integration;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Sankrav.Retail.Integration.Tests;

/// <summary>
/// Every merchant business route is an MVC action. The shared Account adapter owns the browser protocol and private
/// receivers. Only those exact paths and the host infrastructure may use non-MVC endpoints.
/// </summary>
[Collection(IntegrationTestGroup.Name)]
public sealed class MerchantBusinessRouteDeclarationTests(PostgreSqlTestFixture fixture)
{
    private static readonly string[] Hubs = ["/hubs/billing-updates", "/hubs/products", "/hubs/shop-updates"];

    private static readonly string[] Development =
    [
        "/openapi/{documentName}.json",
        "/scalar/favicon.svg",
        "/scalar/scalar.aspnetcore.js",
        "/scalar/scalar.js",
        "/scalar/{documentName?}",
    ];

    private static readonly string[] OutsideControllers =
    [
        "/api/identity/start",
        "/api/identity/invitation",
        "/api/identity/callback",
        "/api/identity/complete",
        "/internal/identity/events",
        "/internal/identity/backchannel-logout",
        "/health/live",
        "/health/ready",
        .. Hubs,
        .. Hubs.Select(hub => hub + "/negotiate"),
        .. Development,
    ];

    [Fact]
    public async Task Only_host_infrastructure_and_the_account_adapter_are_mapped_outside_controllers()
    {
        using var factory = new ApiWebApplicationFactory(fixture);
        await factory.InitializeAsync();

        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .ToArray();
        var outside = endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is null)
            .Select(endpoint => RouteInventoryRows.CanonicalPath(endpoint.RoutePattern))
            .Order(StringComparer.Ordinal);

        Assert.Contains(endpoints, endpoint => endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is not null);
        Assert.Equal(OutsideControllers.Order(StringComparer.Ordinal), outside);
    }
}
