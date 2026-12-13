using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Security;
using ErrorOr;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Gst;
using Sankrav.Retail.Application.Features.Services.Commands.ActivateService;
using Sankrav.Retail.Application.Features.Services.Commands.AddService;
using Sankrav.Retail.Application.Features.Services.Commands.DeactivateService;
using Sankrav.Retail.Application.Features.Services.Commands.UpdateService;
using Sankrav.Retail.Application.Features.Services.DTOs;
using Sankrav.Retail.Application.Features.Services.Queries.GetServices;
using Sankrav.Retail.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Sankrav.Retail.Api.Controllers;

[ApiController]
[Route("api/services")]
[Authorize]
public sealed class ServicesController : AuthenticatedControllerBase
{
    public ServicesController(IMessageBus bus) : base(bus)
    {
    }

    [HttpGet]
    [Authorize(Policy = "OwnerOrManager")]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> GetServices(
        [FromQuery] bool includeInactive = true,
        [FromQuery] string? search = null,
        [FromQuery] GstCatalogueGap? gstGap = null,
        CancellationToken cancellationToken = default)
    {
        var auth = CheckAuthAndShop();
        if (auth is not null)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<ServiceCatalogResultDto>>(
            new GetServicesQuery(UserId!.Value, ActiveShopId!.Value, includeInactive, search, gstGap),
            cancellationToken);

        return result.ToActionResult(Ok);
    }

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost]
    [Authorize(Policy = "OwnerOrManager")]
    [LicenceAction(LicenceAction.OperationalCapacity)]
    [SuspensionAtSource(CheckRecovery = true)]
    public async Task<IActionResult> AddService([FromBody] AddServiceRequest request, CancellationToken cancellationToken)
    {
        var auth = CheckAuthAndShop();
        if (auth is not null)
        {
            return auth;
        }

        var session = SessionClaims.TryRead(User);
        if (session is null)
        {
            return Unauthorized();
        }

        var result = await Bus.InvokeAsync<ErrorOr<ServiceDto>>(
            new AddServiceCommand(
                session,
                request.Name,
                request.Description,
                request.Price,
                request.HsnCode,
                request.TaxRatePercent,
                request.TaxIncluded,
                request.IsActive,
                request.SupplyClass),
            cancellationToken);

        return result.ToActionResult(service => CreatedAtAction(nameof(GetServices), service));
    }
#pragma warning restore CA1062

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPatch("{serviceId:guid}")]
    [Authorize(Policy = "OwnerOrManager")]
    [LicenceAction(LicenceAction.OperationalCapacity)]
    public async Task<IActionResult> UpdateService(
        Guid serviceId,
        [FromBody] UpdateServiceRequest request,
        CancellationToken cancellationToken)
    {
        var auth = CheckAuthAndShop();
        if (auth is not null)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<Success>>(
            new UpdateServiceCommand(
                UserId!.Value,
                ActiveShopId!.Value,
                serviceId,
                request.Name,
                request.Description,
                request.Price,
                request.HsnCode,
                request.TaxRatePercent,
                request.TaxIncluded,
                SessionClaims.TryRead(User),
                request.SupplyClass),
            cancellationToken);

        if (result.IsError)
        {
            return result.Errors.ToList().ToProblemResult();
        }

        return NoContent();
    }
#pragma warning restore CA1062

    [HttpPost("{serviceId:guid}/activate")]
    [Authorize(Policy = "OwnerOrManager")]
    [LicenceAction(LicenceAction.OperationalCapacity)]
    public async Task<IActionResult> ActivateService(Guid serviceId, CancellationToken cancellationToken)
    {
        var auth = CheckAuthAndShop();
        if (auth is not null)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<Success>>(
            new ActivateServiceCommand(UserId!.Value, ActiveShopId!.Value, serviceId, SessionClaims.TryRead(User)),
            cancellationToken);

        if (result.IsError)
        {
            return result.Errors.ToList().ToProblemResult();
        }

        return NoContent();
    }

    [HttpPost("{serviceId:guid}/deactivate")]
    [Authorize(Policy = "OwnerOrManager")]
    [LicenceAction(LicenceAction.OperationalCapacity)]
    public async Task<IActionResult> DeactivateService(Guid serviceId, CancellationToken cancellationToken)
    {
        var auth = CheckAuthAndShop();
        if (auth is not null)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<Success>>(
            new DeactivateServiceCommand(UserId!.Value, ActiveShopId!.Value, serviceId, SessionClaims.TryRead(User)),
            cancellationToken);

        if (result.IsError)
        {
            return result.Errors.ToList().ToProblemResult();
        }

        return NoContent();
    }
}

public sealed record AddServiceRequest(
    string Name,
    string? Description,
    decimal Price,
    string? HsnCode,
    decimal TaxRatePercent,
    bool TaxIncluded,
    bool IsActive,
    GstSupplyClass SupplyClass = GstSupplyClass.Taxable);

public sealed record UpdateServiceRequest(
    string Name,
    string? Description,
    decimal Price,
    string? HsnCode,
    decimal? TaxRatePercent,
    bool TaxIncluded,
    GstSupplyClass SupplyClass = GstSupplyClass.Taxable);
