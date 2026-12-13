using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Tills.Queries.GetTillOperation;

public sealed record GetTillOperationQuery(Guid ShopId, Guid ActorUserId, string OperationType, string OperationKey);
