using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Discounts.Queries.PreviewDiscountRule;

public sealed record PreviewDiscountRuleQuery(
    Guid ActorUserId,
    Guid ShopId,
    DiscountRuleType RuleType,
    decimal Percentage,
    decimal? ThresholdAmount,
    Guid? InventoryBatchId,
    DateTimeOffset? StartsAt,
    DateTimeOffset? EndsAt,
    bool BelowCostConfirmed);
