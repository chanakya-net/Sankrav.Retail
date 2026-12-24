using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Sales.Commands.RecordSale;
using Sankrav.Retail.Application.Features.Sales.Services;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Sales.Services;

public sealed class SaleLineGstRateTests
{
    [Theory]
    [InlineData(5, false)] // the lot's own rate, which the till shows
    [InlineData(12, false)] // the item's rate, edited after the lot came in
    [InlineData(18, true)]
    [InlineData(0, true)]
    public void ChangedLines_ComparesGoodsWithTheLotAndItemRates(int rate, bool changed)
    {
        var lines = SaleLineGstRate.ChangedLines([GoodsLine(rate)], SalesGstMode.Regular);

        Assert.Equal(changed ? [new AffectedSaleLine(1, "Rice", "BC-1", 5m)] : [], lines);
    }

    [Theory]
    [InlineData(18, false)]
    [InlineData(5, true)]
    public void ChangedLines_ComparesAServiceWithItsOwnRate(int rate, bool changed)
    {
        var lines = SaleLineGstRate.ChangedLines([GoodsLine(5), ServiceLine(rate)], SalesGstMode.Regular);

        Assert.Equal(changed ? [new AffectedSaleLine(2, "Repair", "SRV-1", 18m)] : [], lines);
    }

    [Fact]
    public void ChangedLines_IgnoresRatesInAShopThatChargesNoGst()
    {
        Assert.Empty(SaleLineGstRate.ChangedLines([GoodsLine(18)], SalesGstMode.NoGst));
    }

    [Theory]
    [InlineData(ShopRole.Owner, true)]
    [InlineData(ShopRole.Manager, true)]
    [InlineData(ShopRole.Staff, false)]
    [InlineData(null, false)]
    public void MayChange_IsOnlyForOwnersAndManagers(ShopRole? role, bool allowed)
    {
        Assert.Equal(allowed, SaleLineGstRate.MayChange(role));
    }

    private static ValidatedSaleLine GoodsLine(decimal rate)
    {
        var item = Item.Create(
            Guid.NewGuid(), "Rice", null, "pcs", "BC-1", true, Guid.NewGuid(), hsnCode: "1006", defaultTaxRatePercent: 12m);
        var batch = InventoryBatch.Create(
            item.ShopId,
            item.Id,
            "B1",
            quantity: 10m,
            costPrice: 50m,
            mrp: 100m,
            salesPrice: 100m,
            taxRatePercent: 5m,
            taxIncluded: false,
            expiryDate: null,
            manufacturingDate: null,
            supplierId: null,
            createdBy: Guid.NewGuid()).Value;
        return new ValidatedSaleLine(
            new RecordSaleItemCommand("BC-1", "B1", "Rice", 1m, 50m, 100m, 100m, rate, false, batch.Id),
            item,
            batch,
            false);
    }

    private static ValidatedSaleLine ServiceLine(decimal rate)
    {
        var service = Service.Create(Guid.NewGuid(), "SRV-1", "Repair", null, 100m, "998719", 18m, false, true, Guid.NewGuid());
        return new ValidatedSaleLine(
            new RecordSaleItemCommand(
                "SRV-1", string.Empty, "Repair", 1m, 0m, 100m, 100m, rate, false, Guid.Empty,
                LineType: SaleLineType.Service, ServiceId: service.Id),
            SaleLineType.Service,
            null,
            null,
            null,
            service,
            false);
    }
}
