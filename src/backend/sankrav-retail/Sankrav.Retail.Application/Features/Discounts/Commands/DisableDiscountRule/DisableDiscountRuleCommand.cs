using Sankrav.Retail.Application.Common.Security;
namespace Sankrav.Retail.Application.Features.Discounts.Commands.DisableDiscountRule;

public sealed record DisableDiscountRuleCommand(
    Guid UserId,
    Guid ShopId,
    Guid RuleId,
    string? Reason,
    SessionClaims? Session);

