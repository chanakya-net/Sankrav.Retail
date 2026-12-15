using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.Discounts.DTOs;
using Sankrav.Retail.Application.Features.Discounts.Services;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Discounts.Queries.PreviewDiscountRule;

public sealed class PreviewDiscountRuleQueryHandler(
    IUserRepository userRepository,
    IShopRepository shopRepository,
    DiscountRuleValidationService validationService)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<DiscountRulePreviewDto>> Handle(
        PreviewDiscountRuleQuery query,
        CancellationToken cancellationToken)
    {
        var access = await ShopMemberAccess.LoadAsync(
            userRepository,
            shopRepository,
            query.ActorUserId,
            query.ShopId,
            Errors.User.NotFound,
            cancellationToken);
        if (access.IsError)
        {
            return access.FirstError;
        }

        var shop = access.Value.Shop;

        var preview = await validationService.PreviewAsync(
            shop,
            query.RuleType,
            query.Percentage,
            query.ThresholdAmount,
            query.InventoryBatchId,
            query.StartsAt,
            query.EndsAt,
            query.BelowCostConfirmed,
            excludeRuleId: null,
            cancellationToken);

        if (preview.Errors.Count > 0 && preview.Errors.Any(e => e.Code == "discount.error.unsupported_rule_type"))
        {
            return Errors.Discount.UnsupportedRuleType(query.RuleType);
        }

        return preview;
    }
#pragma warning restore CA1062
}
