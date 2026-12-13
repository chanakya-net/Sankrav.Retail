using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Discounts.Commands.CreateDiscountRule;

public sealed record CreateDiscountRuleCommand(
    Guid UserId,
    Guid ShopId,
    DiscountRuleType RuleType,
    string Name,
    string? Description,
    Guid? InventoryBatchId,
    decimal Percentage,
    decimal? ThresholdAmount,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    bool BelowCostConfirmed,
    string? BelowCostConfirmationReason,
    SessionClaims? Session);

