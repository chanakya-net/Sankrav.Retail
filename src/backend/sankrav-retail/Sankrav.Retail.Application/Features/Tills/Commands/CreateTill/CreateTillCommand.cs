namespace Sankrav.Retail.Application.Features.Tills.Commands.CreateTill;

public sealed record CreateTillCommand(Guid ShopId, Guid ActorUserId, string Name, string OperationKey);
