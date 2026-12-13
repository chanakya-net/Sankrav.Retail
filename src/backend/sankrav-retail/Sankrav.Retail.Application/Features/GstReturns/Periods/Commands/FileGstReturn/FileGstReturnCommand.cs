using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.GstReturns.Periods.Commands.FileGstReturn;

public sealed record FileGstReturnCommand(
    Guid ShopId,
    Guid ActorUserId,
    GstReturnType ReturnType,
    DateOnly PeriodStart,
    string ExpectedHash,
    string Arn,
    DateOnly FiledOn,
    string OperationKey,
    SessionClaims? Session);
