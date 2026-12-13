using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.GstReturns.Periods.Queries.GetGstReturnPeriod;

public sealed record GetGstReturnPeriodQuery(
    Guid ShopId,
    Guid ActorUserId,
    GstReturnType ReturnType,
    DateOnly PeriodStart);
