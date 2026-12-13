using Sankrav.Retail.Application.Unit.Tests.Common.Time;
using Sankrav.Retail.Application.Features.Sales.DTOs;
using Sankrav.Retail.Application.Features.Sales.Queries.SearchSellables;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Sales.Queries.SearchSellables;

public sealed class SearchSellablesQueryHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IShopRepository _shopRepository = Substitute.For<IShopRepository>();
    private readonly IInventoryBatchRepository _inventoryBatchRepository = Substitute.For<IInventoryBatchRepository>();
    private readonly IServiceRepository _serviceRepository = Substitute.For<IServiceRepository>();

    private readonly IDiscountRuleRepository _discountRules = Substitute.For<IDiscountRuleRepository>();

    private SearchSellablesQueryHandler CreateHandler() =>
        new(
            _userRepository,
            _shopRepository,
            _inventoryBatchRepository,
            _serviceRepository,
            _discountRules,
            ExpiryTestDoubles.Guard(),
            BusinessTestDoubles.RealClock(),
            ExpiryTestDoubles.Fence(),
            ExpiryTestDoubles.UnitOfWork());

    private static User MakeUser() =>
        User.CreateWithEmail("billing@test.com", "hash", "Billing", "User");

    private static Shop MakeShop() =>
        Shop.Create("Test Shop", "123 Main St", "City", "State", "560001", null, null, null);

    private static ShopMembership MakeMembership(Guid shopId, Guid userId) =>
        ShopMembership.Create(shopId, userId, ShopRole.Owner, true);

    private static Item MakeItem(Guid shopId, string barcode, string name) =>
        Item.Create(shopId, name, null, "kg", barcode, true, Guid.NewGuid());

    private static InventoryBatch MakeBatchWithItem(
        Guid shopId,
        Item item,
        string batchNumber = "B-01",
        decimal cost = 80m,
        decimal price = 100m,
        bool taxIncluded = false)
    {
        var batch = InventoryBatch.Create(
            shopId,
            item.Id,
            batchNumber,
            5m,
            cost,
            120m,
            price,
            18m,
            taxIncluded,
            null,
            null,
            null,
            Guid.NewGuid()).Value;

        typeof(InventoryBatch).GetProperty(
            nameof(InventoryBatch.Item),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public)!
            .SetValue(batch, item);

        return batch;
    }

    private static Service MakeService(Guid shopId, string code, string name, bool isActive = true) =>
        Service.Create(shopId, code, name, "Service description", 250m, "9988", 18m, false, isActive, Guid.NewGuid());

    private static string CreateQrLikeBarcode() =>
        $"QR|01|{Guid.NewGuid():N}|TRACE|{Guid.NewGuid():N}|PAYLOAD|{new string('B', 24)}";

    [Theory]
    [InlineData(TaxRegime.Regular, true, 95, false)]
    [InlineData(TaxRegime.Regular, true, 90, true)]
    [InlineData(TaxRegime.Regular, false, 95, true)]
    [InlineData(TaxRegime.Unregistered, true, 95, true)]
    public async Task Search_OnlyAdvertisesBatchOffersWithinUnitCostCapacity(
        TaxRegime regime,
        bool taxIncluded,
        int cost,
        bool eligible)
    {
        var user = MakeUser();
        var shop = MakeShop();
        typeof(Shop).GetProperty(nameof(Shop.TaxRegime))!.SetValue(shop, regime);
        var item = MakeItem(shop.Id, "BAR-02", "Milk");
        var batch = MakeBatchWithItem(shop.Id, item, cost: cost, price: 118m, taxIncluded: taxIncluded);
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _shopRepository.GetByIdAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(shop);
        _shopRepository.GetMembershipAsync(user.Id, shop.Id, Arg.Any<CancellationToken>()).Returns(MakeMembership(shop.Id, user.Id));
        _inventoryBatchRepository.GetAvailableByBarcodeAsync(shop.Id, item.Barcode, Arg.Any<CancellationToken>()).Returns([batch]);
        _discountRules.GetActiveBatchPercentagesAsync(
            shop.Id,
            Arg.Any<Guid[]>(),
            Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>()).Returns(new Dictionary<Guid, decimal> { [batch.Id] = 10m });

        var result = await CreateHandler().HandleAsync(
            new SearchSellablesQuery(user.Id, shop.Id, item.Barcode, true),
            CancellationToken.None);

        var sellable = Assert.Single(result.Value);
        Assert.Equal(batch.Id, sellable.InventoryBatchId);
        Assert.Equal(eligible ? 10m : null, sellable.ConfiguredBatchRulePercentage);
    }

    [Fact]
    public async Task Handle_WhenOneLotHasAnOffer_AnnotatesOnlyThatLotWithOneScopedLookup()
    {
        var user = MakeUser();
        var shop = MakeShop();
        var item = MakeItem(shop.Id, "BAR-01", "Coffee");
        var regular = MakeBatchWithItem(shop.Id, item);
        var discounted = MakeBatchWithItem(shop.Id, item, "B-02");
        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _shopRepository.GetByIdAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(shop);
        _shopRepository.GetMembershipAsync(user.Id, shop.Id, Arg.Any<CancellationToken>()).Returns(MakeMembership(shop.Id, user.Id));
        _inventoryBatchRepository.GetAvailableByBarcodeAsync(shop.Id, item.Barcode, Arg.Any<CancellationToken>())
            .Returns([regular, discounted]);
        _discountRules.GetActiveBatchPercentagesAsync(
            shop.Id,
            Arg.Is<Guid[]>(ids => ids.Length == 2 && ids.Contains(regular.Id) && ids.Contains(discounted.Id)),
            Arg.Any<DateTimeOffset>(),
            Arg.Any<CancellationToken>()).Returns(new Dictionary<Guid, decimal> { [discounted.Id] = 12.5m });

        var result = await CreateHandler().HandleAsync(
            new SearchSellablesQuery(user.Id, shop.Id, item.Barcode, true),
            CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Null(result.Value.Single(row => row.InventoryBatchId == regular.Id).ConfiguredBatchRulePercentage);
        Assert.Equal(12.5m, result.Value.Single(row => row.InventoryBatchId == discounted.Id).ConfiguredBatchRulePercentage);
        Assert.Single(_discountRules.ReceivedCalls());
    }

    [Fact]
    public async Task Handle_WhenGoodsAndServicesMatch_ReturnsMixedSellables()
    {
        var user = MakeUser();
        var shop = MakeShop();
        var membership = MakeMembership(shop.Id, user.Id);
        var searchTerm = "Rice";
        var item = MakeItem(shop.Id, "BAR-001", "Rice Flour");
        var batch = MakeBatchWithItem(shop.Id, item);
        var service = MakeService(shop.Id, "SVC-001", "Rice Packaging");

        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _shopRepository.GetByIdAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(shop);
        _shopRepository.GetMembershipAsync(user.Id, shop.Id, Arg.Any<CancellationToken>()).Returns(membership);
        _inventoryBatchRepository.SearchAvailableByNameBatchNumberOrBarcodeAsync(
            shop.Id,
            searchTerm,
            Arg.Any<CancellationToken>()).Returns([batch]);
        _serviceRepository.SearchActiveAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>()).Returns([service]);

        var result = await CreateHandler().HandleAsync(new SearchSellablesQuery(user.Id, shop.Id, searchTerm), CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal(SellableKind.Goods, result.Value[0].Kind);
        Assert.Equal(batch.Id, result.Value[0].InventoryBatchId);
        Assert.Equal(("kg", 3), (result.Value[0].Uom, result.Value[0].QuantityScale));
        Assert.Null(result.Value[1].Uom);
        Assert.Null(result.Value[1].QuantityScale);
        Assert.Equal(SellableKind.Service, result.Value[1].Kind);
        Assert.Equal(service.Id, result.Value[1].ServiceId);

        await _inventoryBatchRepository.Received(
            1).SearchAvailableByNameBatchNumberOrBarcodeAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>());
        await _inventoryBatchRepository.DidNotReceive().GetAvailableByBarcodeAsync(
            Arg.Any<Guid>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
        await _serviceRepository.Received(1).SearchActiveAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenTextSearch_WaitsForGoodsSearchBeforeSearchingServices()
    {
        var user = MakeUser();
        var shop = MakeShop();
        var membership = MakeMembership(shop.Id, user.Id);
        var searchTerm = "Rice";
        var item = MakeItem(shop.Id, "BAR-001", "Rice Flour");
        var batch = MakeBatchWithItem(shop.Id, item);
        var service = MakeService(shop.Id, "SVC-001", "Rice Packaging");
        var goodsSearchStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var goodsSearchResult = new TaskCompletionSource<IReadOnlyList<InventoryBatch>>(TaskCreationOptions.RunContinuationsAsynchronously);

        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _shopRepository.GetByIdAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(shop);
        _shopRepository.GetMembershipAsync(user.Id, shop.Id, Arg.Any<CancellationToken>()).Returns(membership);
        _inventoryBatchRepository
            .SearchAvailableByNameBatchNumberOrBarcodeAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                goodsSearchStarted.SetResult();
                return goodsSearchResult.Task;
            });
        _serviceRepository.SearchActiveAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>()).Returns([service]);

        var handlerTask = CreateHandler().HandleAsync(new SearchSellablesQuery(user.Id, shop.Id, searchTerm), CancellationToken.None);

        await goodsSearchStarted.Task.WaitAsync(TimeSpan.FromSeconds(1));
        await _serviceRepository.DidNotReceive().SearchActiveAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>());

        goodsSearchResult.SetResult([batch]);
        var result = await handlerTask;

        Assert.False(result.IsError);
        Assert.Equal(2, result.Value.Count);
        await _serviceRepository.Received(1).SearchActiveAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenOnlyGoodsMatch_ReturnsGoodsOnly()
    {
        var user = MakeUser();
        var shop = MakeShop();
        var membership = MakeMembership(shop.Id, user.Id);
        var searchTerm = "Milk";
        var item = MakeItem(shop.Id, "barcode-123", "Milk");
        var batch = MakeBatchWithItem(shop.Id, item);

        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _shopRepository.GetByIdAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(shop);
        _shopRepository.GetMembershipAsync(user.Id, shop.Id, Arg.Any<CancellationToken>()).Returns(membership);
        _inventoryBatchRepository.SearchAvailableByNameBatchNumberOrBarcodeAsync(
            shop.Id,
            searchTerm,
            Arg.Any<CancellationToken>()).Returns([batch]);
        _serviceRepository.SearchActiveAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>()).Returns([]);

        var result = await CreateHandler().HandleAsync(new SearchSellablesQuery(user.Id, shop.Id, searchTerm), CancellationToken.None);

        Assert.False(result.IsError);
        var sellable = Assert.Single(result.Value);
        Assert.Equal(SellableKind.Goods, sellable.Kind);
        Assert.Equal(item.Barcode, sellable.Barcode);
        Assert.Equal(batch.BatchNumber, sellable.BatchNumber);
        Assert.Equal(batch.Id, sellable.InventoryBatchId);
        Assert.Null(sellable.ServiceId);

        await _inventoryBatchRepository.Received(
            1).SearchAvailableByNameBatchNumberOrBarcodeAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>());
        await _inventoryBatchRepository.DidNotReceive().GetAvailableByBarcodeAsync(
            Arg.Any<Guid>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenOnlyServicesMatch_ReturnsServicesOnly()
    {
        var user = MakeUser();
        var shop = MakeShop();
        var membership = MakeMembership(shop.Id, user.Id);
        var searchTerm = "consult";
        var service = MakeService(shop.Id, "SVC-010", "Consulting");

        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _shopRepository.GetByIdAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(shop);
        _shopRepository.GetMembershipAsync(user.Id, shop.Id, Arg.Any<CancellationToken>()).Returns(membership);
        _inventoryBatchRepository.SearchAvailableByNameBatchNumberOrBarcodeAsync(
            shop.Id,
            searchTerm,
            Arg.Any<CancellationToken>()).Returns([]);
        _serviceRepository.SearchActiveAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>()).Returns([service]);

        var result = await CreateHandler().HandleAsync(new SearchSellablesQuery(user.Id, shop.Id, searchTerm), CancellationToken.None);

        Assert.False(result.IsError);
        var sellable = Assert.Single(result.Value);
        Assert.Equal(SellableKind.Service, sellable.Kind);
        Assert.Equal(service.Id, sellable.ServiceId);
        Assert.Equal(service.Code, sellable.Code);
        Assert.Equal(service.Name, sellable.Name);
        Assert.Equal(service.Price, sellable.Price);
        Assert.Null(sellable.InventoryBatchId);

        await _inventoryBatchRepository.Received(
            1).SearchAvailableByNameBatchNumberOrBarcodeAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>());
        await _inventoryBatchRepository.DidNotReceive().GetAvailableByBarcodeAsync(
            Arg.Any<Guid>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenBarcodeLookupRequested_UsesBarcodeSearchAndSkipsTextSearch()
    {
        var user = MakeUser();
        var shop = MakeShop();
        var membership = MakeMembership(shop.Id, user.Id);
        var searchTerm = CreateQrLikeBarcode();
        var item = MakeItem(shop.Id, "BAR-QR", "QR Rice");
        var batch = MakeBatchWithItem(shop.Id, item);

        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _shopRepository.GetByIdAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(shop);
        _shopRepository.GetMembershipAsync(user.Id, shop.Id, Arg.Any<CancellationToken>()).Returns(membership);
        _inventoryBatchRepository.GetAvailableByBarcodeAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>()).Returns([batch]);
        _serviceRepository.SearchActiveAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>()).Returns([]);

        var result = await CreateHandler().HandleAsync(
            new SearchSellablesQuery(user.Id, shop.Id, searchTerm, true),
            CancellationToken.None);

        Assert.False(result.IsError);
        var sellable = Assert.Single(result.Value);
        Assert.Equal(SellableKind.Goods, sellable.Kind);
        Assert.Equal(batch.Id, sellable.InventoryBatchId);

        await _inventoryBatchRepository.Received(1).GetAvailableByBarcodeAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>());
        await _inventoryBatchRepository.DidNotReceive().SearchAvailableByNameBatchNumberOrBarcodeAsync(
            Arg.Any<Guid>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenBarcodeLookup_ServiceSearchIsNotCalled()
    {
        var user = MakeUser();
        var shop = MakeShop();
        var membership = MakeMembership(shop.Id, user.Id);
        var searchTerm = CreateQrLikeBarcode();
        var item = MakeItem(shop.Id, "BAR-QR", "QR Rice");
        var batch = MakeBatchWithItem(shop.Id, item);

        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _shopRepository.GetByIdAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(shop);
        _shopRepository.GetMembershipAsync(user.Id, shop.Id, Arg.Any<CancellationToken>()).Returns(membership);
        _inventoryBatchRepository.GetAvailableByBarcodeAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>()).Returns([batch]);

        var result = await CreateHandler().HandleAsync(
            new SearchSellablesQuery(user.Id, shop.Id, searchTerm, true),
            CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Single(result.Value);

        await _serviceRepository.DidNotReceive().SearchActiveAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenInactiveServiceExistsInShop_IsNotReturned()
    {
        var user = MakeUser();
        var shop = MakeShop();
        var membership = MakeMembership(shop.Id, user.Id);
        var searchTerm = "consulting";

        _userRepository.GetByIdAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);
        _shopRepository.GetByIdAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(shop);
        _shopRepository.GetMembershipAsync(user.Id, shop.Id, Arg.Any<CancellationToken>()).Returns(membership);
        _inventoryBatchRepository.SearchAvailableByNameBatchNumberOrBarcodeAsync(
            shop.Id,
            searchTerm,
            Arg.Any<CancellationToken>()).Returns([]);
        _serviceRepository.SearchActiveAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>()).Returns([]);

        var result = await CreateHandler().HandleAsync(new SearchSellablesQuery(user.Id, shop.Id, searchTerm), CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Empty(result.Value);
        Assert.DoesNotContain(result.Value, sellable => sellable.Kind == SellableKind.Service);
        await _serviceRepository.Received(1).SearchActiveAsync(shop.Id, searchTerm, Arg.Any<CancellationToken>());
    }
}
