using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Payments.Queries.GetPartyBalances;

public sealed record GetPartyBalancesQuery(
    Guid ActorUserId,
    Guid ActiveShopId,
    PaymentPartyType PartyType,
    Guid PartyId,
    DateOnly? PaymentDate = null);
