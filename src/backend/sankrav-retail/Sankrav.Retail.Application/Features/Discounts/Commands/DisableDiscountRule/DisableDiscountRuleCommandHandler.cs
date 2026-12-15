using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Posting;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Features.Discounts.DTOs;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Discounts.Commands.DisableDiscountRule;

public sealed class DisableDiscountRuleCommandHandler(
    IUserRepository userRepository,
    IShopRepository shopRepository,
    IDiscountRuleRepository discountRuleRepository,
    IUnitOfWork unitOfWork,
    IShopLicenceFence licenceFence,
    ILiveSessionAuthority authority)
{
#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.SourceCorrection)]
    public async Task<ErrorOr<DiscountRuleDto>> Handle(
        DisableDiscountRuleCommand command,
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

        var membership = access.Value.Membership;

        if (membership.Role is not (ShopRole.Owner or ShopRole.Manager))
        {
            return Errors.Shop.PermissionDenied;
        }

        var result = await PostingTransaction.RunAndSaveAsync<DiscountRule>(unitOfWork,
            ct => WriteAsync(command, ct), cancellationToken);
        return result.IsError ? result.Errors : ToDto(result.Value);
    }
#pragma warning restore CA1062

    private async Task<ErrorOr<DiscountRule>> WriteAsync(DisableDiscountRuleCommand command, CancellationToken cancellationToken)
    {
        var lease = await licenceFence.EnterForSessionAsync(authority, command.Session, command.UserId,
            command.ShopId, LicenceAction.SourceCorrection, cancellationToken);
        if (lease.IsError)
        {
            return lease.Errors;
        }

        if (lease.Value.CurrentDecision().EnforcedDenial() is { } denial)
        {
            return denial;
        }

        var rule = await discountRuleRepository.GetByIdAsync(command.RuleId, cancellationToken);
        if (rule is null || rule.ShopId != command.ShopId)
        {
            return Errors.Discount.DiscountRuleNotFound;
        }

        if (lease.Value.CurrentDecision().ExistingSourceDenial(rule.CreatedAt) is { } sourceDenial)
        {
            return sourceDenial;
        }

        var result = rule.Disable(command.Reason, DateTimeOffset.UtcNow, command.UserId);
        if (result.IsError)
        {
            return result.Errors;
        }

        discountRuleRepository.Update(rule);

        return rule;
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

