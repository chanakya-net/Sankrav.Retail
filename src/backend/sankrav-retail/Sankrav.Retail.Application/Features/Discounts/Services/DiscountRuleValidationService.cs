using Sankrav.Retail.Application.Features.Discounts.DTOs;
using Sankrav.Retail.Application.Features.Sales.Services;
using Sankrav.Retail.Application.Features.Sales.Services.Pricing;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Discounts.Services;

public sealed class DiscountRuleValidationService(
    IInventoryBatchRepository inventoryBatchRepository,
    IDiscountRuleRepository discountRuleRepository)
{
    private const int SampleCap = 5;

#pragma warning disable IB1004 // Preserve the existing call contract and argument order.
    public async Task<DiscountRulePreviewDto> PreviewAsync(
        Shop shop,
        DiscountRuleType ruleType,
        decimal percentage,
        decimal? thresholdAmount,
        Guid? inventoryBatchId,
        DateTimeOffset? startsAt,
        DateTimeOffset? endsAt,
        bool belowCostConfirmed,
        Guid? excludeRuleId,
        CancellationToken cancellationToken)
#pragma warning restore IB1004
    {
        ArgumentNullException.ThrowIfNull(shop);
        var errors = new List<DiscountRulePreviewMessageDto>();
        var infos = new List<DiscountRulePreviewMessageDto>();

        if (percentage <= 0 || percentage > 100)
        {
            errors.Add(new("discount.error.percent_out_of_range", "Percentage must be greater than 0 and at most 100."));
            return new DiscountRulePreviewDto(0, [], [], null, errors, infos);
        }

        if (startsAt.HasValue && endsAt.HasValue && endsAt <= startsAt)
        {
            errors.Add(new("discount.error.window_invalid", "EndsAt must be after StartsAt."));
            return new DiscountRulePreviewDto(0, [], [], null, errors, infos);
        }

        return ruleType switch
        {
            DiscountRuleType.BatchPercentage =>
                await PreviewBatchRuleAsync(
                    shop,
                    percentage,
                    inventoryBatchId,
                    new PreviewOptions(startsAt, endsAt, belowCostConfirmed, excludeRuleId),
                    (errors, infos),
                    cancellationToken),
            DiscountRuleType.SalePercentage or DiscountRuleType.SaleThresholdPercentage =>
                await PreviewSaleLevelRuleAsync(
                    shop,
                    new SaleRule(ruleType, percentage, thresholdAmount),
                    new PreviewOptions(startsAt, endsAt, belowCostConfirmed, excludeRuleId),
                    (errors, infos),
                    cancellationToken),
            _ => new DiscountRulePreviewDto(0, [], [], null,
                [new("discount.error.unsupported_rule_type", $"Discount rule type '{ruleType}' is not supported.")], infos)
        };
    }

    private readonly record struct PreviewOptions(
        DateTimeOffset? StartsAt,
        DateTimeOffset? EndsAt,
        bool BelowCostConfirmed,
        Guid? ExcludeRuleId);

    private async Task<DiscountRulePreviewDto> PreviewBatchRuleAsync(
        Shop shop,
        decimal percentage,
        Guid? inventoryBatchId,
        PreviewOptions previewOptions,
        (List<DiscountRulePreviewMessageDto> Errors, List<DiscountRulePreviewMessageDto> Infos) messages,
        CancellationToken cancellationToken)
    {
        var shopId = shop.Id;
        var (startsAt, endsAt, belowCostConfirmed, excludeRuleId) = previewOptions;
        var (errors, infos) = messages;

        if (!inventoryBatchId.HasValue)
        {
            errors.Add(new("discount.error.batch_required", "Batch ID is required for batch percentage rules."));
            return new DiscountRulePreviewDto(0, [], [], null, errors, infos);
        }

        var batch = await inventoryBatchRepository.GetByIdWithItemAsync(
            inventoryBatchId.Value, shopId, cancellationToken);

        if (batch is null)
        {
            errors.Add(new("discount.error.batch_not_found", "Inventory batch was not found."));
            return new DiscountRulePreviewDto(0, [], [], null, errors, infos);
        }

        if (batch.IsVoided)
        {
            errors.Add(new("discount.error.batch_voided", "Cannot apply a discount rule to a voided batch."));
        }

        var existingRules = await discountRuleRepository.GetAllActiveByBatchAsync(
            shopId, inventoryBatchId.Value, cancellationToken);

        var overlapping = existingRules
            .Where(r => !excludeRuleId.HasValue || r.Id != excludeRuleId.Value)
            .Where(r => WindowsOverlap(r.StartsAt, r.EndsAt, startsAt, endsAt))
            .ToList();

        if (overlapping.Count > 0)
        {
            errors.Add(new("discount.error.overlap",
                $"This batch already has {overlapping.Count} active discount rule(s) with an overlapping time window."));
        }

        var batchDto = ToBatchDto(batch, percentage, SalesGstPolicy.From(shop.TaxRegime));
        var isBelowCost = batchDto.DiscountedPrice < batchDto.CostPrice;
        var safeMaxPct = ComputeSafeMax(batchDto);

        if (isBelowCost && !belowCostConfirmed)
        {
            errors.Add(new("discount.error.below_cost_confirmation_required",
                "This discount would result in selling below cost. Confirm with belowCostConfirmed=true to proceed."));
        }

        var affectedCount = batch.IsVoided ? 0 : 1;
        IReadOnlyList<DiscountRulePreviewBatchDto> affectedSample = batch.IsVoided ? [] : [batchDto];
        IReadOnlyList<DiscountRulePreviewBatchDto> belowCostSample = isBelowCost && !batch.IsVoided ? [batchDto] : [];

        return new DiscountRulePreviewDto(affectedCount, affectedSample, belowCostSample, safeMaxPct, errors, infos);
    }

    private readonly record struct SaleRule(
        DiscountRuleType RuleType,
        decimal Percentage,
        decimal? ThresholdAmount);

    private async Task<DiscountRulePreviewDto> PreviewSaleLevelRuleAsync(
        Shop shop,
        SaleRule saleRule,
        PreviewOptions previewOptions,
        (List<DiscountRulePreviewMessageDto> Errors, List<DiscountRulePreviewMessageDto> Infos) messages,
        CancellationToken cancellationToken)
    {
        var (ruleType, percentage, thresholdAmount) = saleRule;
        var shopId = shop.Id;
        var (startsAt, endsAt, belowCostConfirmed, excludeRuleId) = previewOptions;
        var (errors, infos) = messages;

        if (ruleType == DiscountRuleType.SaleThresholdPercentage)
        {
            if (!thresholdAmount.HasValue || thresholdAmount.Value <= 0)
            {
                errors.Add(new("discount.error.threshold_required",
                    "ThresholdAmount is required and must be positive for threshold-based rules."));
                return new DiscountRulePreviewDto(0, [], [], null, errors, infos);
            }
        }

        var allBatches = await inventoryBatchRepository.GetByShopAsync(shopId, cancellationToken);
        var sellable = allBatches.Where(b => !b.IsVoided && b.Quantity > 0).ToList();

        if (sellable.Count == 0)
        {
            infos.Add(new("discount.info.no_affected_batches", "No active sellable batches found in this shop."));
            return new DiscountRulePreviewDto(0, [], [], null, errors, infos);
        }

        await AddSaleRuleOverlapInfoAsync(shopId, startsAt, endsAt, excludeRuleId, infos, cancellationToken);

        var mode = SalesGstPolicy.From(shop.TaxRegime);
        var batchDtos = sellable.Select(batch => ToBatchDto(batch, percentage, mode)).ToList();
        var belowCostDtos = batchDtos.Where(b => b.DiscountedPrice < b.CostPrice).ToList();
        var safeMaxPct = batchDtos.Min(ComputeSafeMax);

        if (belowCostDtos.Count > 0 && !belowCostConfirmed)
        {
            errors.Add(new("discount.error.below_cost_confirmation_required",
                $"This discount would result in selling {belowCostDtos.Count} batch(es) below cost. "
                + "Confirm with belowCostConfirmed=true to proceed."));
        }

        return new DiscountRulePreviewDto(
            sellable.Count,
            batchDtos.Take(SampleCap).ToList(),
            belowCostDtos.Take(SampleCap).ToList(),
            safeMaxPct,
            errors,
            infos);
    }

    private async Task AddSaleRuleOverlapInfoAsync(
        Guid shopId,
        DateTimeOffset? startsAt,
        DateTimeOffset? endsAt,
        Guid? excludeRuleId,
        List<DiscountRulePreviewMessageDto> infos,
        CancellationToken cancellationToken)
    {
        var existing = await discountRuleRepository.GetByShopAsync(shopId, cancellationToken);
        var saleLevel = existing
            .Where(r => r.IsActive
                && (!excludeRuleId.HasValue || r.Id != excludeRuleId.Value)
                && r.InventoryBatchId is null
                && (r.RuleType == DiscountRuleType.SalePercentage || r.RuleType == DiscountRuleType.SaleThresholdPercentage)
                && WindowsOverlap(r.StartsAt, r.EndsAt, startsAt, endsAt))
            .ToList();

        if (saleLevel.Count > 0)
        {
            infos.Add(new("discount.info.possible_overlap_sale_rules",
                $"This shop already has {saleLevel.Count} active sale-level discount rule(s) with an overlapping time window."));
        }
    }

    // Show sample revenue and compare it with cost on the same one-unit basis as checkout.
    private static DiscountRulePreviewBatchDto ToBatchDto(InventoryBatch batch, decimal percentage, SalesGstMode mode)
    {
        var taxIncluded = batch.TaxIncluded && mode != SalesGstMode.NoGst;
        var price = SalePricingMath.RoundMoney(
            SalePricingMath.ExtractPreTaxAmount(1m, batch.SalesPrice, batch.TaxRatePercent, taxIncluded));
        var discount = SalePricingMath.CalculatePercentDiscount(percentage, price);
        return new(
            batch.Id,
            batch.Item?.Name ?? string.Empty,
            batch.BatchNumber,
            price,
            SaleEconomicsCalculator.RecordedCost(1m, batch.CostPrice),
            price - discount);
    }

    private static decimal? ComputeSafeMax(DiscountRulePreviewBatchDto batch)
    {
        if (batch.CostPrice <= 0m)
        {
            return null;
        }

        var capacity = SalePricingMath.CalculateDiscountCapacity(batch.SalesPrice, batch.CostPrice);
        return SalePricingMath.ComputeSafeMaxPercent(batch.SalesPrice, capacity);
    }

    private static bool WindowsOverlap(
        DateTimeOffset? existStart, DateTimeOffset? existEnd,
        DateTimeOffset? newStart, DateTimeOffset? newEnd)
    {
        bool existEndAfterNewStart = !existEnd.HasValue || !newStart.HasValue || existEnd > newStart;
        bool existStartBeforeNewEnd = !existStart.HasValue || !newEnd.HasValue || existStart < newEnd;
        return existEndAfterNewStart && existStartBeforeNewEnd;
    }
}
