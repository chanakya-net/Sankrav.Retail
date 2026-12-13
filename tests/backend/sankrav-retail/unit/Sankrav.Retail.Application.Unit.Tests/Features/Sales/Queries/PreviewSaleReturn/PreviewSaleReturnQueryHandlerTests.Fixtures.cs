using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Operations;
using Sankrav.Retail.Application.Features.Payments.Services;
using Sankrav.Retail.Application.Unit.Tests.Common.Time;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Application.Features.Expiry;
using Sankrav.Retail.Application.Unit.Tests.Common;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Sales.Queries.PreviewSaleReturn;
using Sankrav.Retail.Application.Features.Sales.Services.Returns;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Domain.ValueObjects;
using NSubstitute;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Sales.Queries.PreviewSaleReturn;

public partial class PreviewSaleReturnQueryHandlerTests
{
    private SalePreviewFixture ArrangeSale(
        ShopRole role,
        DateOnly? expiryDate = null,
        decimal itemDiscountAmount = 0m,
        decimal saleDiscountAmount = 0m,
        decimal soldQuantity = 5m,
        string? itemUom = null)
    {
        var user = User.CreateWithEmail("user@test.com", "hash", "Test", "User");
        var shop = Shop.Create("Shop", "Address", "City", "State", "560001", null, null, null);
        var itemId = Guid.NewGuid();
        if (itemUom is not null)
        {
            var policyItem = Item.Create(shop.Id, "Item", "d", itemUom, "BC-001", true, user.Id);
            itemId = policyItem.Id;
            _itemRepository.GetByIdsAsync(shop.Id, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
                .Returns([policyItem]);
        }

        var batch = InventoryBatch.Create(
            shop.Id,
            itemId,
            "B-001",
            quantity: 10m,
            costPrice: 80m,
            mrp: 120m,
            salesPrice: 100m,
            taxRatePercent: 10m,
            taxIncluded: false,
            expiryDate,
            manufacturingDate: null,
            supplierId: null,
            user.Id).Value;
        var saleItem = SaleItem.CreateGoods(
            shop.Id,
            itemId,
            batch.Id,
            lineName: "Item",
            lineCode: "BC-001",
            quantity: soldQuantity,
            costPrice: 80m,
            salesPrice: 100m,
            mrp: 120m,
            taxRatePercent: 10m,
            isPriceIncludingTax: false,
            hasPriceMismatch: false,
            itemDiscountAmount: itemDiscountAmount,
            saleDiscountAmount: saleDiscountAmount);

        var totalAmount = saleItem.TotalAmount;
        var totalTaxAmount = saleItem.TaxAmount;

        var sale = TestSales.Create(
            shop.Id,
            "INV-001",
            Guid.NewGuid(),
            "Customer",
            null,
            PaymentMethod.Credit,
            DateTimeOffset.UtcNow,
            paidAmount: 0m,
            dueAmount: totalAmount,
            totalAmount: totalAmount,
            totalTaxAmount: totalTaxAmount,
            [saleItem]);

        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _shopRepository.GetByIdAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(shop);
        _shopRepository.GetMembershipAsync(user.Id, shop.Id, Arg.Any<CancellationToken>())
            .Returns(ShopMembership.Create(shop.Id, user.Id, role, true));
        _shopRepository.GetActiveRoleAsync(user.Id, shop.Id, Arg.Any<CancellationToken>()).Returns(role);
        _saleRepository.GetByIdAsync(sale.Id, shop.Id, Arg.Any<CancellationToken>()).Returns(sale);
        _saleReturnRepository.GetBySaleAsync(shop.Id, sale.Id, Arg.Any<CancellationToken>()).Returns([]);
        _inventoryBatchRepository.GetByIdAsync(batch.Id, Arg.Any<CancellationToken>()).Returns(batch);
        _invoiceBalances.ArrangeOpenInvoice(sale);
        _customerLedgerEntryRepository.GetCustomerBalanceAsync(shop.Id, sale.CustomerId!.Value, Arg.Any<CancellationToken>())
            .Returns(sale.DueAmount);

        return new SalePreviewFixture(user, shop, sale, saleItem, batch);
    }

#pragma warning disable IB1004 // Keep existing fixture arguments and test data bindings.
    private static PreviewSaleReturnQuery Query(
        Guid userId,
        Guid shopId,
        Guid saleId,
        Guid saleItemId,
        decimal quantity,
        SaleReturnCondition condition = SaleReturnCondition.Restockable,
        decimal? approvedRefundAmount = null,
        decimal? dueReductionOverrideAmount = null,
        string? notes = null) =>
#pragma warning restore IB1004
        new(
            userId,
            shopId,
            saleId,
            dueReductionOverrideAmount,
            DueOverrideReason: null,
            [new PreviewSaleReturnItemQuery(saleItemId, quantity, SaleLineType.Goods, condition, approvedRefundAmount, Notes: notes)]);

    private static SaleReturn MakeSaleReturn(
        Guid shopId,
        Guid saleId,
        Guid saleItemId,
        decimal quantity,
        bool voided = false)
    {
        var returnItem = SaleReturnItem.Create(
            shopId,
            saleId,
            saleItemId,
            quantity,
            SaleReturnCondition.Restockable,
            originalCostPrice: 80m,
            originalSalesPrice: 100m,
            originalTaxRatePercent: 10m,
            originalIsPriceIncludingTax: false,
            maxRefundAmount: quantity * 110m,
            approvedRefundAmount: quantity * 110m,
            taxableAmount: quantity * 100m,
            taxAmount: quantity * 10m,
            notes: null).Value;

        var line = new SaleReturnLineInput(
            returnItem.ShopId,
            returnItem.SaleItemId,
            returnItem.Quantity,
            returnItem.Condition,
            returnItem.OriginalCostPrice,
            returnItem.OriginalSalesPrice,
            returnItem.OriginalTaxRatePercent,
            returnItem.OriginalIsPriceIncludingTax,
            returnItem.MaxRefundAmount,
            returnItem.ApprovedRefundAmount,
            returnItem.TaxableAmount,
            returnItem.TaxAmount,
            returnItem.Notes);

        var saleReturn = SaleReturn.Record(
            shopId,
            saleId,
            $"RET-{Guid.NewGuid():N}",
            DateTimeOffset.UtcNow,
            global::Sankrav.Retail.Domain.ValueObjects.BusinessDay.InDefaultZone(DateTimeOffset.UtcNow),
            Guid.NewGuid(),
            notes: null,
            totalRefundAmount: quantity * 110m,
            dueReductionAmount: 0m,
            payoutAmount: quantity * 110m,
            payoutDestination: ReturnPayoutDestination.Refund,
            totalTaxableAmount: quantity * 100m,
            totalTaxAmount: quantity * 10m,
            customerBalanceBefore: null,
            customerBalanceAfter: null,
            [line]).Value;

        if (voided)
        {
            saleReturn.Void(
                DateTimeOffset.UtcNow,
                global::Sankrav.Retail.Domain.Common.BusinessCalendar.DateOf(DateTimeOffset.UtcNow),
                Guid.NewGuid(),
                "Mistake");
        }

        return saleReturn;
    }

    private sealed record SalePreviewFixture(
        User User,
        Shop Shop,
        Sale Sale,
        SaleItem SaleItem,
        InventoryBatch Batch);
}
