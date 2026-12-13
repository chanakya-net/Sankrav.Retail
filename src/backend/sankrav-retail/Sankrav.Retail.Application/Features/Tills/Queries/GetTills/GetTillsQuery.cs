using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Tills.Queries.GetTills;

public sealed record GetTillsQuery(Guid ShopId, Guid ActorUserId);
