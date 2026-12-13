using Sankrav.Retail.Application.Common.Security;
namespace Sankrav.Retail.Application.Features.PostingPeriods.Commands.ReopenPostingPeriod;

public sealed record ReopenPostingPeriodCommand(
    Guid ShopId,
    Guid ActorUserId,
    DateOnly PeriodStart,
    string Reason,
    string OperationKey,
    SessionClaims? Session,
    bool AcknowledgeFiledReturn = false);
