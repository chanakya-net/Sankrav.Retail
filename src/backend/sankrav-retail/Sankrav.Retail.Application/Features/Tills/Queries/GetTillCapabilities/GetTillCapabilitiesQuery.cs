using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Tills.Queries.GetTillCapabilities;

public sealed record GetTillCapabilitiesQuery(Guid ShopId, Guid ActorUserId);
