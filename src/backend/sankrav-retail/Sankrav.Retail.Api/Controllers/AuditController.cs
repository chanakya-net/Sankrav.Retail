using ErrorOr;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Application.Common.Audit;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Features.Audit.Commands.RebuildAuditTable;
using Sankrav.Retail.Application.Features.Audit.Queries.ListRecentAuditEvents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Sankrav.Retail.Api.Controllers;

public sealed record RebuildAuditTableRequest(
    DateOnly FromUtcDay,
    DateOnly ToUtcDay);

[ApiController]
[Route("api/audit")]
[Authorize(Policy = "OwnerOnly")]
public sealed class AuditController(IMessageBus bus) : AuthenticatedControllerBase(bus)
{
#pragma warning disable IB1004 // Preserve action parameter names and binding sources.
    [HttpGet("events")]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> ListEvents(
        [FromQuery] DateTimeOffset? from = null,
        [FromQuery] DateTimeOffset? to = null,
        [FromQuery] string? action = null,
        [FromQuery] string? entityType = null,
        [FromQuery] string? entityId = null,
        [FromQuery] Guid? actorUserId = null,
        [FromQuery] string? cursor = null,
        [FromQuery] int limit = 50,
        CancellationToken cancellationToken = default)
#pragma warning restore IB1004
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<ListAuditEventsResponse>>(
            new ListRecentAuditEventsQuery(
                ActiveShopId!.Value,
                UserId!.Value,
                from,
                to,
                action,
                entityType,
                entityId,
                actorUserId,
                cursor,
                limit),
            cancellationToken);

        return result.ToActionResult(Ok);
    }

#pragma warning disable CA1062 // Keep model binding and action checks ahead of any null check on request.
    [HttpPost("tables/rebuild")]
    [LicenceAction(LicenceAction.History)]
    public async Task<IActionResult> RebuildTables(
        [FromBody] RebuildAuditTableRequest request,
        CancellationToken cancellationToken = default)
    {
        if (CheckAuthAndShop() is { } auth)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<AuditTableRebuildResult>>(
            new RebuildAuditTableCommand(
                ActiveShopId!.Value,
                request.FromUtcDay,
                request.ToUtcDay,
                UserId!.Value),
            cancellationToken);

        return result.ToActionResult(Ok);
    }
#pragma warning restore CA1062
}
