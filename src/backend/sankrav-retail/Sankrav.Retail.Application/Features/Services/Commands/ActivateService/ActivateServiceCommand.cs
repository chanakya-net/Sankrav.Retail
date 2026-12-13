using Sankrav.Retail.Application.Common.Security;
namespace Sankrav.Retail.Application.Features.Services.Commands.ActivateService;

public sealed record ActivateServiceCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    Guid ServiceId,
    SessionClaims? Session);
