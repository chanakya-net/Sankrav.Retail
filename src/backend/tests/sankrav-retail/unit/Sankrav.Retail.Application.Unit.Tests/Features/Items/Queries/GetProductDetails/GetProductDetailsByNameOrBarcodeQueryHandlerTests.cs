using Sankrav.Retail.Tests.Fixtures;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Security;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Features.Items.Queries.GetProductDetails;
using ErrorOr;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Items.Queries.GetProductDetails;

public class GetProductDetailsByNameOrBarcodeQueryHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IItemRepository _itemRepository = Substitute.For<IItemRepository>();
    private readonly IInventoryBatchRepository _inventoryBatchRepository = Substitute.For<IInventoryBatchRepository>();
    private readonly ISupplierRepository _supplierRepository = Substitute.For<ISupplierRepository>();
    private readonly IExternalProductLookupService _externalProductLookupService = Substitute.For<IExternalProductLookupService>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();

    [Fact]
    public async Task HandleAsync_WhenUserMissing_ReturnsUserNotFound()
    {
        var query = CreateQuery(Guid.NewGuid(), Guid.NewGuid(), productName: "Rice", barcode: null);
        _userRepository.GetByIdWithDetailsAsync(query.UserId, Arg.Any<CancellationToken>()).Returns((User?)null);

        var sut = CreateSut();
        var result = await sut.HandleAsync(query, CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal(Errors.Auth.UserNotFound.Code, result.FirstError.Code);
    }

    [Fact]
    public async Task HandleAsync_WhenMembershipMissing_ReturnsMembershipNotFound()
    {
        var user = User.FromAccount("owner@test.com", "Owner User");
        var query = CreateQuery(user.Id, Guid.NewGuid(), productName: "Rice", barcode: null);
        _userRepository.GetByIdWithDetailsAsync(query.UserId, Arg.Any<CancellationToken>()).Returns(user);

        var sut = CreateSut();
        var result = await sut.HandleAsync(query, CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal(Errors.Shop.MembershipNotFound.Code, result.FirstError.Code);
    }

    [Fact]
    public async Task HandleAsync_WhenBatchHasActiveSupplier_ReturnsSupplierDetails()
    {
        var owner = User.FromAccount("owner@test.com", "Owner One");
        var shop = Shop.Create("Main", "Address", "City", "State", "560001", null, null, null);
        owner.AddShopMembership(ShopMembership.Create(shop.Id, owner.Id, ShopRole.Owner, true));

        var item = Item.Create(shop.Id, "Rice", "Premium Rice", "kg", "111", true, owner.Id);
        item.UpdateTaxDefaults("1001", 18m, false);
        var supplier = Supplier.Create(
            owner.Id,
            "Acme Foods",
            null,
            null,
            new("Street", "City", "560001"),
            TestSupplierProfiles.Karnataka,
            true,
            false);
        var batch = CreateBatch(
            shop.Id,
            item.Id,
            owner.Id,
            supplier.Id,
            costPrice: 80m,
            mrp: 120m,
            salesPrice: 100m,
            taxRatePercent: 5m,
            taxIncluded: true);

        _userRepository.GetByIdWithDetailsAsync(owner.Id, Arg.Any<CancellationToken>()).Returns(owner);
        _itemRepository.GetByNameAsync(shop.Id, "Rice", Arg.Any<CancellationToken>()).Returns(item);
        _inventoryBatchRepository.GetByItemAsync(shop.Id, item.Id, Arg.Any<CancellationToken>()).Returns([batch]);
        _supplierRepository.GetByIdAsync(supplier.Id, Arg.Any<CancellationToken>()).Returns(supplier);

        var sut = CreateSut();
        var result = await sut.HandleAsync(
            CreateQuery(owner.Id, shop.Id, productName: "Rice", barcode: null),
            CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal("Rice", result.Value.Name);
        Assert.Equal("Premium Rice", result.Value.Description);
        Assert.Equal("kg", result.Value.Uom);
        Assert.Equal(80m, result.Value.CostPrice);
        Assert.Equal(120m, result.Value.Mrp);
        Assert.Equal(100m, result.Value.SalesPrice);
        Assert.Equal(supplier.Id, result.Value.SupplierId);
        Assert.Equal("Acme Foods", result.Value.SupplierName);
        Assert.True(result.Value.TaxIncluded);
        Assert.Equal(5m, result.Value.TaxRatePercent);
        Assert.Equal("1001", result.Value.HsnCode);

        await _itemRepository.DidNotReceive().AddAsync(Arg.Any<Item>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAndCommitAsync(Arg.Any<CancellationToken>());
        await _externalProductLookupService.DidNotReceive().LookupByBarcodeAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenBatchHasInactiveSupplier_FallsBackToProductTaxDefaults()
    {
        var owner = User.FromAccount("owner@test.com", "Owner One");
        var shop = Shop.Create("Main", "Address", "City", "State", "560001", null, null, null);
        owner.AddShopMembership(ShopMembership.Create(shop.Id, owner.Id, ShopRole.Owner, true));

        var barcode = CreateQrLikeBarcode();
        var item = Item.Create(shop.Id, "Tea", null, "box", barcode, true, owner.Id);
        item.UpdateTaxDefaults("0902", 18m, true);
        var inactiveSupplier = Supplier.Create(
            owner.Id,
            "Old Supplier",
            null,
            null,
            new("Street", "City", "560001"),
            TestSupplierProfiles.Karnataka,
            false,
            false);
        var batch = CreateBatch(
            shop.Id,
            item.Id,
            owner.Id,
            inactiveSupplier.Id,
            costPrice: 20m,
            mrp: 30m,
            salesPrice: 25m,
            taxRatePercent: 12m,
            taxIncluded: true);

        _userRepository.GetByIdWithDetailsAsync(owner.Id, Arg.Any<CancellationToken>()).Returns(owner);
        _itemRepository.GetByBarcodeAsync(shop.Id, barcode, Arg.Any<CancellationToken>()).Returns(item);
        _inventoryBatchRepository.GetByItemAsync(shop.Id, item.Id, Arg.Any<CancellationToken>()).Returns([batch]);
        _supplierRepository.GetByIdAsync(inactiveSupplier.Id, Arg.Any<CancellationToken>()).Returns(inactiveSupplier);

        var sut = CreateSut();
        var result = await sut.HandleAsync(
            CreateQuery(owner.Id, shop.Id, productName: null, barcode: barcode),
            CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal("Tea", result.Value.Name);
        Assert.Null(result.Value.SupplierId);
        Assert.Null(result.Value.SupplierName);
        Assert.True(result.Value.TaxIncluded);
        Assert.Equal(18m, result.Value.TaxRatePercent);
        Assert.Equal("0902", result.Value.HsnCode);
    }

    [Fact]
    public async Task HandleAsync_WhenBarcodeMissingInDb_UsesExternalLookup_PersistsItemAndReturnsDefaults()
    {
        var owner = User.FromAccount("owner@test.com", "Owner One");
        var shop = Shop.Create("Main", "Address", "City", "State", "560001", null, null, null);
        owner.AddShopMembership(ShopMembership.Create(shop.Id, owner.Id, ShopRole.Owner, true));

        var barcode = CreateQrLikeBarcode();

        Item? persistedItem = null;

        _userRepository.GetByIdWithDetailsAsync(owner.Id, Arg.Any<CancellationToken>()).Returns(owner);
        _itemRepository.GetByBarcodeAsync(shop.Id, barcode, Arg.Any<CancellationToken>()).Returns((Item?)null);
        _externalProductLookupService.LookupByBarcodeAsync(barcode, Arg.Any<CancellationToken>())
            .Returns(new ExternalProductLookupResult("Lookup Rice", "From external API", null));
        _itemRepository.AddAsync(Arg.Do<Item>(item => persistedItem = item), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        _inventoryBatchRepository.GetByItemAsync(shop.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var sut = CreateSut();
        var result = await sut.HandleAsync(
            CreateQuery(owner.Id, shop.Id, productName: null, barcode: barcode),
            CancellationToken.None);

        Assert.False(result.IsError);
        Assert.NotNull(persistedItem);
        Assert.Equal("Lookup Rice", persistedItem.Name);
        Assert.Equal(barcode, persistedItem.Barcode);

        Assert.Equal("Lookup Rice", result.Value.Name);
        Assert.Equal("From external API", result.Value.Description);
        Assert.Equal("Unit", result.Value.Uom);
        Assert.Equal(0m, result.Value.CostPrice);
        Assert.Equal(0m, result.Value.Mrp);
        Assert.Equal(0m, result.Value.SalesPrice);
        Assert.Null(result.Value.SupplierId);
        Assert.Null(result.Value.SupplierName);
        Assert.False(result.Value.TaxIncluded);
        Assert.Equal(0m, result.Value.TaxRatePercent);
        Assert.Null(result.Value.HsnCode);

        await _externalProductLookupService.Received(1).LookupByBarcodeAsync(barcode, Arg.Any<CancellationToken>());
        await _itemRepository.Received(1).AddAsync(Arg.Any<Item>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAndCommitAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(ShopRole.Owner, 1)]
    [InlineData(ShopRole.Manager, 1)]
    [InlineData(ShopRole.Staff, 0)]
    public async Task HandleAsync_WhenFoundOutsideTheShop_AddsItToTheCatalogueOnlyForOwnersAndManagers(ShopRole role, int saved)
    {
        var caller = User.FromAccount("caller@test.com", "Caller");
        var shop = Shop.Create("Main", "Address", "City", "State", "560001", null, null, null);
        caller.AddShopMembership(ShopMembership.Create(shop.Id, caller.Id, role, true));
        var barcode = CreateQrLikeBarcode();
        _userRepository.GetByIdWithDetailsAsync(caller.Id, Arg.Any<CancellationToken>()).Returns(caller);
        _itemRepository.GetByBarcodeAsync(shop.Id, barcode, Arg.Any<CancellationToken>()).Returns((Item?)null);
        _externalProductLookupService.LookupByBarcodeAsync(barcode, Arg.Any<CancellationToken>())
            .Returns(new ExternalProductLookupResult("Lookup Rice", "From external API", "kg"));
        _inventoryBatchRepository.GetByItemAsync(shop.Id, Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns([]);

        var result = await CreateSut().HandleAsync(
            CreateQuery(caller.Id, shop.Id, productName: null, barcode: barcode),
            CancellationToken.None);

        Assert.Equal("Lookup Rice", result.Value.Name);
        Assert.Equal("From external API", result.Value.Description);
        Assert.Equal("kg", result.Value.Uom);
        await _itemRepository.Received(saved).AddAsync(Arg.Any<Item>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(saved).SaveChangesAndCommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenBarcodeMissingInDb_AndExternalLookupFails_ReturnsNotFound()
    {
        var owner = User.FromAccount("owner@test.com", "Owner One");
        var shop = Shop.Create("Main", "Address", "City", "State", "560001", null, null, null);
        owner.AddShopMembership(ShopMembership.Create(shop.Id, owner.Id, ShopRole.Owner, true));

        var barcode = CreateQrLikeBarcode();
        _userRepository.GetByIdWithDetailsAsync(owner.Id, Arg.Any<CancellationToken>()).Returns(owner);
        _itemRepository.GetByBarcodeAsync(shop.Id, barcode, Arg.Any<CancellationToken>()).Returns((Item?)null);
        _externalProductLookupService.LookupByBarcodeAsync(barcode, Arg.Any<CancellationToken>())
            .Returns((ExternalProductLookupResult?)null);

        var sut = CreateSut();
        var result = await sut.HandleAsync(
            CreateQuery(owner.Id, shop.Id, productName: null, barcode: barcode),
            CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal("product.not_found", result.FirstError.Code);

        await _itemRepository.DidNotReceive().AddAsync(Arg.Any<Item>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAndCommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenExternalLookupReturnsError_PropagatesError()
    {
        var owner = User.FromAccount("owner@test.com", "Owner One");
        var shop = Shop.Create("Main", "Address", "City", "State", "560001", null, null, null);
        owner.AddShopMembership(ShopMembership.Create(shop.Id, owner.Id, ShopRole.Owner, true));

        var barcode = CreateQrLikeBarcode();
        _userRepository.GetByIdWithDetailsAsync(owner.Id, Arg.Any<CancellationToken>()).Returns(owner);
        _itemRepository.GetByBarcodeAsync(shop.Id, barcode, Arg.Any<CancellationToken>()).Returns((Item?)null);
        _externalProductLookupService.LookupByBarcodeAsync(barcode, Arg.Any<CancellationToken>())
            .Returns(Error.Failure("product.lookup.failed", "External lookup failed."));

        var sut = CreateSut();
        var result = await sut.HandleAsync(
            CreateQuery(owner.Id, shop.Id, productName: null, barcode: barcode),
            CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal("product.lookup.failed", result.FirstError.Code);
        await _itemRepository.DidNotReceive().AddAsync(Arg.Any<Item>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAndCommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenExistingItemHasNoBatches_ReturnsProductDefaultsWithZeroPricing()
    {
        var owner = User.FromAccount("owner@test.com", "Owner One");
        var shop = Shop.Create("Main", "Address", "City", "State", "560001", null, null, null);
        owner.AddShopMembership(ShopMembership.Create(shop.Id, owner.Id, ShopRole.Owner, true));

        var barcode = CreateQrLikeBarcode();
        var item = Item.Create(shop.Id, "Known", null, "kg", barcode, true, owner.Id);
        item.UpdateTaxDefaults("HSN-123", 12m, true);

        _userRepository.GetByIdWithDetailsAsync(owner.Id, Arg.Any<CancellationToken>()).Returns(owner);
        _itemRepository.GetByBarcodeAsync(shop.Id, barcode, Arg.Any<CancellationToken>()).Returns(item);
        _inventoryBatchRepository.GetByItemAsync(shop.Id, item.Id, Arg.Any<CancellationToken>()).Returns([]);

        var sut = CreateSut();
        var result = await sut.HandleAsync(
            CreateQuery(owner.Id, shop.Id, productName: null, barcode: barcode),
            CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal("Known", result.Value.Name);
        Assert.Equal("kg", result.Value.Uom);
        Assert.Equal(0m, result.Value.CostPrice);
        Assert.Equal(0m, result.Value.Mrp);
        Assert.Equal(0m, result.Value.SalesPrice);
        Assert.Null(result.Value.SupplierId);
        Assert.Null(result.Value.SupplierName);
        Assert.True(result.Value.TaxIncluded);
        Assert.Equal(12m, result.Value.TaxRatePercent);
        Assert.Equal("HSN-123", result.Value.HsnCode);
        await _externalProductLookupService.DidNotReceive().LookupByBarcodeAsync(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    private static string CreateQrLikeBarcode() =>
        $"QR|01|{Guid.NewGuid():N}|TRACE|{Guid.NewGuid():N}|PAYLOAD|{new string('A', 24)}";

    private DefinitionCreationTransaction CreateTransaction()
    {
        var authority = Substitute.For<ILiveSessionAuthority>();
        authority.IsValidAsync(Arg.Any<SessionClaims>(), Arg.Any<CancellationToken>()).Returns(true);
        return new(_unitOfWork, authority, Substitute.For<IShopLicenceFence>());
    }

    private GetProductDetailsByNameOrBarcodeQueryHandler CreateSut() =>
        new(
            _userRepository,
            _itemRepository,
            _inventoryBatchRepository,
            _supplierRepository,
            _externalProductLookupService,
            CreateTransaction(),
            Substitute.For<ISuspensionAccessReader>(),
            _unitOfWork);

    private static GetProductDetailsByNameOrBarcodeQuery CreateQuery(
        Guid userId,
        Guid shopId,
        string? productName,
        string? barcode) =>
        new(new(userId, Guid.NewGuid(), 0, 0, shopId, "Owner"), productName, barcode);

#pragma warning disable IB1004 // Keep existing fixture arguments and test data bindings.
    private static InventoryBatch CreateBatch(
        Guid shopId,
        Guid itemId,
        Guid actorId,
        Guid? supplierId,
        decimal costPrice,
        decimal mrp,
        decimal salesPrice,
        decimal taxRatePercent,
        bool taxIncluded)
#pragma warning restore IB1004
    {
        var batchResult = InventoryBatch.Create(
            shopId,
            itemId,
            batchNumber: "B-001",
            quantity: 10m,
            costPrice: costPrice,
            mrp: mrp,
            salesPrice: salesPrice,
            taxRatePercent: taxRatePercent,
            taxIncluded: taxIncluded,
            expiryDate: null,
            manufacturingDate: null,
            supplierId: supplierId,
            createdBy: actorId);

        return batchResult.Value;
    }
}
