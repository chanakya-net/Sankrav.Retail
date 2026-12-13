using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.GstReturns.Periods.Commands.PrepareGstReturn;

public sealed record PrepareGstReturnCommand(
    Guid ShopId,
    Guid ActorUserId,
    GstReturnType ReturnType,
    DateOnly PeriodStart,
    string ExpectedHash,
    string OperationKey,
    SessionClaims? Session);
