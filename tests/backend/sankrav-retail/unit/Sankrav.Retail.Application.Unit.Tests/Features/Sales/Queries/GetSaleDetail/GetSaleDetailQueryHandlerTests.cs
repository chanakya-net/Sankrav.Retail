using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Sales.DTOs;
using Sankrav.Retail.Application.Features.Sales.Queries.GetSaleDetail;
using Sankrav.Retail.Application.Features.Sales.Services.Returns;
using Sankrav.Retail.Application.Features.Payments.Services;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Domain.ValueObjects;
using NSubstitute;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Sales.Queries.GetSaleDetail;

public partial class GetSaleDetailQueryHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IShopRepository _shopRepository = Substitute.For<IShopRepository>();
    private readonly ISaleRepository _saleRepository = Substitute.For<ISaleRepository>();
    private readonly ISaleReturnRepository _saleReturnRepository = Substitute.For<ISaleReturnRepository>();
    private readonly IItemRepository _itemRepository = Substitute.For<IItemRepository>();
    private readonly ICreditNoteRepository _creditNoteRepository = Substitute.For<ICreditNoteRepository>();

    private readonly ICustomerLedgerEntryRepository _ledger = Substitute.For<ICustomerLedgerEntryRepository>();

    private GetSaleDetailQueryHandler CreateHandler() =>
        new(
            _userRepository,
            _shopRepository,
            _saleRepository,
            _saleReturnRepository,
            _itemRepository,
            _creditNoteRepository,
            Substitute.For<ISaleCancellationRepository>(),
            new SaleReturnBalance(_ledger, Substitute.For<IInvoiceBalanceReader>()));

    [Theory]
    [InlineData(ShopRole.Owner, 450, 0, 450)]
    [InlineData(ShopRole.Manager, 80, 150, 80)]
    [InlineData(ShopRole.Owner, 0, 0, 0)]
    [InlineData(ShopRole.Owner, 450, 350, 450)]
    [InlineData(ShopRole.Staff, 450, 150, null)]
    public async Task SaleDetail_ReportsOnlyTheDueAvailableToReduceOnReturn(
        ShopRole role, int balance, int invoiceDue, int? expected)
    {
        var user = MakeUser();
        var shop = MakeShop();
        var item = Item.Create(shop.Id, "Rice", null, "kg", "BC-001", true, user.Id);
        var customerId = Guid.NewGuid();
        var sale = TestSales.Create(
            shop.Id, "INV-001", customerId, "Customer", null, PaymentMethod.Cash, DateTimeOffset.UtcNow,
            paidAmount: 550m - invoiceDue,
            dueAmount: invoiceDue,
            totalAmount: 550m,
            totalTaxAmount: 50m,
            [MakeSaleItem(shop.Id, item.Id)]);
        ArrangeAuthorizedSale(user, shop, sale, item);
        _shopRepository.GetMembershipAsync(user.Id, shop.Id, Arg.Any<CancellationToken>())
            .Returns(ShopMembership.Create(shop.Id, user.Id, role, true));
        _saleReturnRepository.GetBySaleAsync(shop.Id, sale.Id, Arg.Any<CancellationToken>()).Returns([]);
        _ledger.GetCustomerBalanceAsync(shop.Id, customerId, Arg.Any<CancellationToken>()).Returns((decimal)balance);

        var result = await CreateHandler().Handle(new GetSaleDetailQuery(user.Id, shop.Id, sale.Id), CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal((decimal)invoiceDue, result.Value.DueAmount);
        Assert.Equal((decimal?)expected, result.Value.ReturnOutstandingDue);
    }

    private static User MakeUser() =>
        User.CreateWithEmail("test@test.com", "hash", "Test", "User");

    private static Shop MakeShop() =>
        Shop.Create("Test Shop", "123 Main St", "City", "State", "560001", null, null, null);

    private static ShopMembership MakeMembership(Guid shopId, Guid userId) =>
        ShopMembership.Create(shopId, userId, ShopRole.Owner, true);

    private static SaleItem MakeSaleItem(
        Guid shopId,
        Guid itemId,
        decimal quantity = 5m,
        string lineName = "Rice",
        string lineCode = "BC-001") =>
        SaleItem.CreateGoods(
            shopId,
            itemId,
            Guid.NewGuid(),
            lineName: lineName,
            lineCode: lineCode,
            quantity,
            costPrice: 80m,
            salesPrice: 100m,
            mrp: 120m,
            taxRatePercent: 10m,
            isPriceIncludingTax: false,
            hasPriceMismatch: false);

    private static SaleItem MakeServiceSaleItem(
        Guid shopId,
        Guid serviceId,
        decimal quantity = 1m,
        string lineName = "Consultation",
        string lineCode = "SRV-001") =>
        SaleItem.CreateService(
            shopId,
            serviceId,
            lineName: lineName,
            lineCode: lineCode,
            quantity,
            costPrice: 0m,
            salesPrice: 300m,
            mrp: 0m,
            taxRatePercent: 0m,
            isPriceIncludingTax: false,
            hasPriceMismatch: false);

    private static Sale MakeSale(Guid shopId, SaleItem saleItem) =>
        TestSales.Create(
            shopId,
            "INV-001",
            null,
            null,
            null,
            PaymentMethod.Cash,
            DateTimeOffset.UtcNow,
            paidAmount: 550m,
            dueAmount: 0m,
            totalAmount: 550m,
            totalTaxAmount: 50m,
            [saleItem]);

    private static SaleReturn MakeSaleReturn(
        Guid shopId,
        Guid saleId,
        Guid saleItemId,
        decimal quantity,
        bool voided = false,
        ReturnPayoutDestination payoutDestination = ReturnPayoutDestination.Refund)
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
            maxRefundAmount: quantity * 100m,
            approvedRefundAmount: quantity * 100m,
            taxableAmount: quantity * 100m,
            taxAmount: quantity * 10m,
            notes: "Accepted").Value;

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
            "Customer returned items",
            totalRefundAmount: quantity * 100m,
            dueReductionAmount: 0m,
            payoutAmount: quantity * 100m,
            payoutDestination: payoutDestination,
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

    private void ArrangeAuthorizedSale(User user, Shop shop, Sale sale, Item item)
    {
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _shopRepository.GetByIdAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(shop);
        _shopRepository.GetMembershipAsync(user.Id, shop.Id, Arg.Any<CancellationToken>())
            .Returns(MakeMembership(shop.Id, user.Id));
        _saleRepository.GetByIdAsync(sale.Id, shop.Id, Arg.Any<CancellationToken>()).Returns(sale);
        _itemRepository.GetByIdsAsync(shop.Id, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([item]);
    }
}
