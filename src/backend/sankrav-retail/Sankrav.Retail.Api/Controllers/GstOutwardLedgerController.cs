using ErrorOr;
using Sankrav.Retail.Api.Extensions;
using Sankrav.Retail.Api.Filters.Audit;
using Sankrav.Retail.Application.Common.Audit;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.GstLedger;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Wolverine;

namespace Sankrav.Retail.Api.Controllers;

[ApiController]
[Route("api/gst/outward-ledger")]
[Authorize]
public sealed class GstOutwardLedgerController(IMessageBus bus) : AuthenticatedControllerBase(bus)
{
    [HttpGet("gaps")]
    [Authorize(Policy = "OwnerOrManager")]
    [LicenceAction(LicenceAction.History)]
    [AuditedRead(AuditActions.ReportViewed, "Report", ReportKind = "GstOutwardGaps")]
    public async Task<IActionResult> GetGaps(
        [FromQuery] string? from,
        [FromQuery] string? to,
        CancellationToken cancellationToken)
    {
        var auth = CheckAuthAndShop();
        if (auth is not null)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<GstOutwardLedgerGapsDto>>(
            new GetGstOutwardLedgerGapsQuery(
                ActiveShopId!.Value,
                UserId!.Value,
                from ?? string.Empty,
                to ?? string.Empty),
            cancellationToken);

        return result.ToActionResult(Ok);
    }

    [HttpPost("backfill")]
    [Authorize(Policy = "OwnerOnly")]
    [LicenceAction(LicenceAction.OperationalCapacity)]
    [SuspensionAtSource]
    public async Task<IActionResult> Backfill(CancellationToken cancellationToken)
    {
        var auth = CheckAuthAndShop();
        if (auth is not null)
        {
            return auth;
        }

        var result = await Bus.InvokeAsync<ErrorOr<GstOutwardBackfillResult>>(
            new BackfillGstOutwardLinesCommand(ActiveShopId!.Value, UserId!.Value)
            {
                Session = SessionClaims.TryRead(User),
            },
            cancellationToken);

        return result.ToActionResult(Ok);
    }
}
