using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Posting;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.Discounts.DTOs;
using Sankrav.Retail.Application.Features.Discounts.Services;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Discounts.Commands.CreateDiscountRule;

public sealed class CreateDiscountRuleCommandHandler(
    IUserRepository userRepository,
    IShopRepository shopRepository,
    IDiscountRuleRepository discountRuleRepository,
    DiscountRuleValidationService validationService,
    IUnitOfWork unitOfWork,
    IShopLicenceFence licenceFence,
    ILiveSessionAuthority authority)
{
#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.OperationalCapacity)]
    public async Task<ErrorOr<DiscountRuleDto>> HandleAsync(
        CreateDiscountRuleCommand command,
        CancellationToken cancellationToken)
    {
        var access = await ShopMemberAccess.LoadAsync(
            userRepository,
            shopRepository,
            command.UserId,
            command.ShopId,
            Errors.User.NotFound,
            cancellationToken);
        if (access.IsError)
        {
            return access.FirstError;
        }

        var shop = access.Value.Shop;
        var membership = access.Value.Membership;

        if (membership.Role is not (ShopRole.Owner or ShopRole.Manager))
        {
            return Errors.Shop.PermissionDenied;
        }

        var result = await PostingTransaction.RunAndSaveAsync<DiscountRule>(unitOfWork,
            ct => WriteAsync(command, shop, ct), cancellationToken);
        return result.IsError ? result.Errors : ToDto(result.Value);
    }
#pragma warning restore CA1062

    private async Task<ErrorOr<DiscountRule>> WriteAsync(
        CreateDiscountRuleCommand command,
        Shop shop,
        CancellationToken cancellationToken)
    {
        var lease = await licenceFence.EnterForSessionAsync(authority, command.Session, command.UserId,
            command.ShopId, LicenceAction.OperationalCapacity, cancellationToken);
        if (lease.IsError)
        {
            return lease.Errors;
        }

        if (lease.Value.CurrentDecision().EnforcedDenial() is { } denial)
        {
            return denial;
        }

        var preview = await validationService.PreviewAsync(
            shop,
            command.RuleType,
            command.Percentage,
            command.ThresholdAmount,
            command.InventoryBatchId,
            command.StartsAt,
            command.EndsAt,
            command.BelowCostConfirmed,
            excludeRuleId: null,
            cancellationToken);

        if (preview.Errors.Count > 0)
        {
            return Errors.Discount.InvalidDiscountRule(preview.Errors);
        }

        if (preview.BelowCostSample.Count > 0
            && command.BelowCostConfirmed && string.IsNullOrWhiteSpace(command.BelowCostConfirmationReason))
        {
            return Errors.Discount.BelowCostConfirmationReasonRequired;
        }

        if (lease.Value.CurrentDecision().EnforcedDenial() is { } currentDenial)
        {
            return currentDenial;
        }

        var ruleResult = DiscountRule.Create(
            command.ShopId,
            command.RuleType,
            command.Name,
            command.Description,
            command.InventoryBatchId,
            command.Percentage,
            command.ThresholdAmount,
            command.StartsAt,
            command.EndsAt,
            command.BelowCostConfirmed,
            command.BelowCostConfirmationReason,
            command.UserId);

        if (ruleResult.IsError)
        {
            return ruleResult.Errors;
        }

        await discountRuleRepository.AddAsync(ruleResult.Value, cancellationToken);

        return ruleResult.Value;
    }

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
