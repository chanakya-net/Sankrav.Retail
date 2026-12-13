using Sankrav.Retail.Application.Common.Security;
namespace Sankrav.Retail.Application.Features.Services.Commands.DeactivateService;

public sealed record DeactivateServiceCommand(
    Guid ActorUserId,
    Guid ActiveShopId,
    Guid ServiceId,
    SessionClaims? Session);
