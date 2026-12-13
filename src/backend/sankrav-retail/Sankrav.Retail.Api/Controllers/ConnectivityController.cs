using Sankrav.Retail.Application.Common.Licensing;
using Microsoft.AspNetCore.Mvc;

namespace Sankrav.Retail.Api.Controllers;

[ApiController]
[Route("api/ping")]
public sealed class ConnectivityController : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [LicenceAction(LicenceAction.Health)]
    public IActionResult Ping() => Ok(new PingResponse(DateTimeOffset.UtcNow));
}

public sealed record PingResponse(DateTimeOffset ServerTime);
