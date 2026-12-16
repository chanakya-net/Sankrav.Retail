namespace Sankrav.Retail.Application.Features.Tills.Commands.OpenPersonalTill;

public sealed record OpenPersonalTillCommand(
    Guid ShopId,
    Guid ActorUserId,
    string Name,
    decimal OpeningFloat,
    string OperationKey);
