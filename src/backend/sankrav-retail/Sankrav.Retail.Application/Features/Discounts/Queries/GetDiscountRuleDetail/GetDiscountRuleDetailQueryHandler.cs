using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.Discounts.DTOs;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Discounts.Queries.GetDiscountRuleDetail;

public sealed class GetDiscountRuleDetailQueryHandler(
    IUserRepository userRepository,
    IShopRepository shopRepository,
    IDiscountRuleRepository discountRuleRepository)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<DiscountRuleDto>> Handle(
        GetDiscountRuleDetailQuery query,
        CancellationToken cancellationToken)
    {
        var access = await ShopMemberAccess.LoadAsync(
            userRepository,
            shopRepository,
            query.UserId,
            query.ShopId,
            Errors.User.NotFound,
            cancellationToken);
        if (access.IsError)
        {
            return access.FirstError;
        }

        var rule = await discountRuleRepository.GetByIdAsync(query.RuleId, cancellationToken);
        if (rule is null || rule.ShopId != query.ShopId)
        {
            return Errors.Discount.DiscountRuleNotFound;
        }

        return ToDto(rule);
    }
#pragma warning restore CA1062

    private static DiscountRuleDto ToDto(DiscountRule rule) =>
        new(
            rule.Id,
            rule.RuleType,
            rule.Name,
            rule.Description,
            rule.InventoryBatchId,
            rule.Percentage,
            rule.ThresholdAmount,
            rule.StartsAt,
            rule.EndsAt,
            rule.IsActive,
            rule.DisabledAt,
            rule.DisabledReason,
            rule.BelowCostConfirmed,
            rule.BelowCostConfirmationReason,
            rule.ReplacesRuleId,
            rule.ReplacedByRuleId,
            rule.CreatedAt,
            rule.UpdatedAt);
}

