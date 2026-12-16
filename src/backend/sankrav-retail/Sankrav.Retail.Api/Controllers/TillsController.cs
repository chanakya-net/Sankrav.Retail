using Sankrav.Retail.Application.Common.Licensing;
using System.Text.Json.Serialization;
using ErrorOr;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Application.Features.Tills;
using Sankrav.Retail.Application.Features.Tills.Commands.OpenPersonalTill;
using Sankrav.Retail.Application.Features.Tills.Commands.RecordTillCashMovement;
using Sankrav.Retail.Application.Features.Tills.Commands.CloseTill;
using Sankrav.Retail.Application.Features.Tills.Commands.ReviewTillClose;
using Sankrav.Retail.Application.Features.Tills.Queries.GetTillSessions;
using Sankrav.Retail.Application.Features.Tills.Queries.GetTillSession;
using Sankrav.Retail.Application.Features.Tills.Queries.GetTillOperation;
using Sankrav.Retail.Application.Features.Tills.Queries.GetTillCapabilities;
using Sankrav.Retail.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Sankrav.Retail.Api.Controllers;

[ApiController]
[Route("api/tills")]
[Authorize]
public sealed class TillsController(IMessageBus bus) : AuthenticatedControllerBase(bus)
{
    [HttpGet("capabilities")]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> Capabilities(CancellationToken ct)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<TillCapabilitiesDto>>(
            new GetTillCapabilitiesQuery(ActiveShopId!.Value, UserId!.Value),
            ct);
        return result.ToActionResult(Ok);
    }
    [HttpGet("sessions")]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> Sessions([FromQuery] TillSessionState? state, [FromQuery] DateOnly? businessDate,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<TillPage<TillSessionDto>>>(
            new GetTillSessionsQuery(ActiveShopId!.Value, UserId!.Value, state, businessDate, page, pageSize),
            ct);
        return result.ToActionResult(Ok);
    }
    [HttpGet("sessions/{id:guid}")]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> Session(
        Guid id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<TillSessionDetailDto>>(
            new GetTillSessionQuery(ActiveShopId!.Value, UserId!.Value, id, page, pageSize),
            ct);
        return result.ToActionResult(Ok);
    }
#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost("sessions")]
    [LicenceAction(LicenceAction.OperationalCapacity)]
    [SuspensionAtSource]
    public async Task<IActionResult> OpenPersonal(OpenPersonalTillRequest request, CancellationToken ct)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<TillSessionDto>>(
            new OpenPersonalTillCommand(
                ActiveShopId!.Value,
                UserId!.Value,
                request.Name,
                request.OpeningFloat,
                request.OperationKey),
            ct);
        return result.ToActionResult(Ok);
    }
#pragma warning restore CA1062
#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost("sessions/{id:guid}/cash-movements")]
    [LicenceAction(LicenceAction.OperationalCapacity)]
    [SuspensionAtSource]
    public async Task<IActionResult> Move(Guid id, TillCashMovementRequest request, CancellationToken ct)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<TillSessionDto>>(
            new RecordTillCashMovementCommand(
                ActiveShopId!.Value,
                UserId!.Value,
                id,
                request.Direction,
                request.Amount,
                request.Reason,
                request.ExpectedVersion,
                request.OperationKey),
            ct);
        return result.ToActionResult(Ok);
    }
#pragma warning restore CA1062
#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost("sessions/{id:guid}/close")]
    [LicenceAction(LicenceAction.TillCompletion)]
    [SuspensionAtSource]
    public async Task<IActionResult> Close(Guid id, CloseTillRequest request, CancellationToken ct)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<TillSessionDto>>(new CloseTillCommand(ActiveShopId!.Value, UserId!.Value, id,
            request.CountedCash,
            request.Reason,
            request.ExpectedVersion,
            request.OperationKey,
            request.OverrideReason,
            request.FinalizeOverdue), ct);
        return result.ToActionResult(Ok);
    }
#pragma warning restore CA1062
#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost("sessions/{id:guid}/review")]
    [LicenceAction(LicenceAction.TillCompletion)]
    [SuspensionAtSource]
    public async Task<IActionResult> Review(Guid id, ReviewTillCloseRequest request, CancellationToken ct)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<TillSessionDto>>(new ReviewTillCloseCommand(ActiveShopId!.Value, UserId!.Value, id,
            request.Reason, request.ExpectedVersion, request.OperationKey), ct);
        return result.ToActionResult(Ok);
    }
#pragma warning restore CA1062
    [HttpGet("operations/{type}/{key}")]
    [LicenceAction(LicenceAction.Recovery)]
    public async Task<IActionResult> Operation(string type, string key, CancellationToken ct)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<TillOperationDto>>(
            new GetTillOperationQuery(ActiveShopId!.Value, UserId!.Value, type, key),
            ct);
        return result.ToActionResult(Ok);
    }
}

public sealed record OpenPersonalTillRequest(
    string Name,
    [property: JsonRequired] decimal OpeningFloat,
    string OperationKey);
/// <param name="Direction">1 for cash in, -1 for cash out.</param>
public sealed record TillCashMovementRequest(
    decimal Direction,
    decimal Amount,
    string Reason,
    uint ExpectedVersion,
    string OperationKey);
public sealed record CloseTillRequest(
    [property: JsonRequired] decimal CountedCash,
    string? Reason,
    uint ExpectedVersion,
    string OperationKey,
    string? OverrideReason = null,
    bool FinalizeOverdue = false);
public sealed record ReviewTillCloseRequest(string Reason, uint ExpectedVersion, string OperationKey);
