using System.Diagnostics;
using Sankrav.Retail.Application.Features.Sales.Services.Pricing;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Sales.Services;

/// <summary>
/// Web and mobile work out the same split offline and the server compares it, so the allocation may
/// not move by a single paisa from the one-paisa-at-a-time rule it was first written as.
/// </summary>
public sealed class SaleDiscountAllocationTests
{
    [Fact]
    public void AllocateSaleDiscountAmounts_MatchesTheOnePaisaAtATimeRuleForEveryGeneratedSale()
    {
        var random = new Random(20261224);
        var redistributed = 0;
        for (var sale = 0; sale < 20_000; sale++)
        {
            var drafts = GenerateDrafts(random);
            var subtotal = random.Next(4) == 0
                ? random.Next(1, 5_000) / 100m
                : Math.Max(0.01m, drafts.Sum(draft => draft.TaxableAfterItemDiscount));
            var discount = random.Next(1, 40_000) / 100m;

            var expected = AllocateOnePaisaAtATime(drafts, subtotal, discount, out var leftover);
            var actual = SalePricingMath.AllocateSaleDiscountAmounts(drafts, drafts.Count, subtotal, discount);

            Assert.Equal(expected, actual);
            redistributed += leftover > drafts.Count ? 1 : 0;
        }

        Assert.True(redistributed > 1_000, $"Only {redistributed} sales needed more than one round.");
    }

    [Fact]
    public void AllocateSaleDiscountAmounts_ForAHugeLeftover_DoesNotCountEveryPaisa()
    {
        // The first line can take almost nothing, so nearly the whole discount is leftover for the others.
        LineDraft[] drafts =
        [
            Draft(0, taxable: 90_000_000_000m, capacity: 0.01m),
            Draft(1, taxable: 5_000_000_000m, capacity: 5_000_000_000m),
            Draft(2, taxable: 5_000_000_000m, capacity: 5_000_000_000m),
        ];
        var elapsed = Stopwatch.StartNew();

        var actual = SalePricingMath.AllocateSaleDiscountAmounts(drafts, 3, 100_000_000_000m, 8_000_000_000m);

        Assert.Equal([0.01m, 4_000_000_000m, 3_999_999_999.99m], actual);
        Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(5), $"Took {elapsed.Elapsed}.");
    }

    private static List<LineDraft> GenerateDrafts(Random random)
    {
        var count = random.Next(1, 9);
        var scale = random.Next(3) switch { 0 => 20, 1 => 2_000, _ => 20_000 };
        return Enumerable.Range(0, count)
            .Select(index =>
            {
                var taxable = random.Next(0, scale) / 100m;
                var capacity = random.Next(5) switch
                {
                    0 => taxable,
                    1 => 0m,
                    2 => 0.01m,
                    _ => random.Next(0, scale) / 100m,
                };
                return Draft(index, taxable, capacity);
            })
            .ToList();
    }

    private static LineDraft Draft(int index, decimal taxable, decimal capacity) =>
        new(
            LineIndex: index,
            LineType: SaleLineType.Goods,
            InventoryBatchId: Guid.Empty,
            ServiceId: null,
            Quantity: 1m,
            CostPrice: 0m,
            SalesPrice: taxable,
            TaxRatePercent: 0m,
            IsPriceIncludingTax: false,
            PreTaxBeforeDiscount: taxable,
            CostTotal: 0m,
            ItemDiscountAmount: 0m,
            TaxableAfterItemDiscount: taxable,
            SaleDiscountCapacity: capacity,
            MaxAllowedItemDiscountFlat: 0m,
            MaxAllowedItemDiscountPercent: 0m,
            ConfiguredBatchRuleId: null,
            ConfiguredBatchRulePercentage: null,
            IsSaleDiscountEligible: true);

    /// <summary>The original loop, kept as the reference the allocation must reproduce.</summary>
    private static decimal[] AllocateOnePaisaAtATime(
        List<LineDraft> drafts,
        decimal eligibleSubtotal,
        decimal saleDiscountAmount,
        out long leftover)
    {
        var totalCents = SalePricingMath.ToCents(saleDiscountAmount);
        var subtotalCents = SalePricingMath.ToCents(eligibleSubtotal);
        var allocations = new long[drafts.Count];
        var remainders = new decimal[drafts.Count];
        var capacities = drafts.Select(draft => SalePricingMath.ToCents(draft.SaleDiscountCapacity)).ToArray();
        for (var i = 0; i < drafts.Count; i++)
        {
            var weightCents = SalePricingMath.ToCents(drafts[i].TaxableAfterItemDiscount);
            if (weightCents <= 0)
            {
                continue;
            }

            var exactShare = (decimal)totalCents * weightCents / subtotalCents;
            var floorShare = (long)Math.Floor(exactShare);
            allocations[i] = Math.Min(floorShare, capacities[i]);
            remainders[i] = exactShare - floorShare;
        }

        leftover = totalCents - allocations.Sum();
        var remaining = leftover;
        var candidates = Enumerable.Range(0, drafts.Count)
            .Where(i => allocations[i] < capacities[i])
            .OrderByDescending(i => remainders[i])
            .ToList();
        var idx = 0;
        while (remaining > 0 && candidates.Count > 0)
        {
            var i = candidates[idx];
            if (allocations[i] < capacities[i])
            {
                allocations[i] += 1;
                remaining -= 1;
            }

            idx++;
            if (idx >= candidates.Count)
            {
                idx = 0;
            }

            if (idx == 0 && candidates.All(j => allocations[j] >= capacities[j]))
            {
                break;
            }
        }

        return allocations.Select(SalePricingMath.FromCents).ToArray();
    }
}
