using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.PurchaseOrders.Queries.GetPurchaseOrderDetail;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Sankrav.Retail.Application.Unit.Tests.Features.PurchaseOrders.Queries.GetPurchaseOrderDetail;

public class GetPurchaseOrderDetailQueryHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IPurchaseOrderRepository _poRepository = Substitute.For<IPurchaseOrderRepository>();
    private readonly IItemRepository _itemRepository = Substitute.For<IItemRepository>();

    private GetPurchaseOrderDetailQueryHandler CreateHandler() =>
        new(PurchaseOrderAccessTestDoubles.History(_userRepository), _poRepository, _itemRepository);

    [Fact]
    public async Task HandleAsync_WhenPoNotFound_ReturnsNotFound()
    {
        var actor = User.CreateWithEmail("staff@test.com", "hash", "S", "U");
        var shop = Shop.Create("Main", "Addr", "City", "State", "560001", null, null, null);
        actor.AddShopMembership(ShopMembership.Create(shop.Id, actor.Id, ShopRole.Staff, true));

        _userRepository.GetByIdWithDetailsAsync(actor.Id, Arg.Any<CancellationToken>()).Returns(actor);
        _poRepository.GetByShopAndIdAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>())
            .Returns((PurchaseOrder?)null);

        var result = await CreateHandler().HandleAsync(
            new GetPurchaseOrderDetailQuery(
                actor.Id,
                shop.Id,
                Guid.NewGuid(),
                Session: PurchaseOrderAccessTestDoubles.Session(actor.Id, shop.Id)),
            CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal(Errors.PurchaseOrder.NotFound.Code, result.FirstError.Code);
    }

    [Fact]
    public async Task HandleAsync_WhenFound_ReturnsDetailDto()
    {
        var actor = User.CreateWithEmail("owner@test.com", "hash", "O", "U");
        var shop = Shop.Create("Main", "Addr", "City", "State", "560001", null, null, null);
        actor.AddShopMembership(ShopMembership.Create(shop.Id, actor.Id, ShopRole.Owner, true));

        var itemId = Guid.NewGuid();
        var po = PurchaseOrder.CreateDraft(
            shop.Id,
            "PO-2026-000001",
            null,
            DateOnly.FromDateTime(DateTime.UtcNow.Date),
            DateOnly.FromDateTime(DateTime.UtcNow.Date.AddDays(3)),
            "SUP-1",
            "some notes");
        po.AddLine(itemId, "Widget", 3, 50m);

        _userRepository.GetByIdWithDetailsAsync(actor.Id, Arg.Any<CancellationToken>()).Returns(actor);
        _poRepository.GetByShopAndIdAsync(
                shop.Id,
                po.Id,
                Arg.Any<CancellationToken>())
            .Returns(po);

        var result = await CreateHandler().HandleAsync(
            new GetPurchaseOrderDetailQuery(actor.Id, shop.Id, po.Id, Session: PurchaseOrderAccessTestDoubles.Session(actor.Id, shop.Id)),
            CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal("PO-2026-000001", result.Value.PurchaseOrderNumber);
        Assert.Equal("SUP-1", result.Value.SupplierReferenceNumber);
        Assert.Equal("some notes", result.Value.Notes);
        var returnLine = Assert.Single(result.Value.Lines);
        Assert.Equal(itemId, returnLine.ItemId);
        Assert.Equal(150m, result.Value.ExpectedTotal);

        await _poRepository.Received(1).GetByShopAndIdAsync(
            shop.Id,
            po.Id,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenActorNotMember_ReturnsMembershipError()
    {
        var actor = User.CreateWithEmail("owner@test.com", "hash", "O", "U");
        var shop = Shop.Create("Main", "Addr", "City", "State", "560001", null, null, null);
        _userRepository.GetByIdWithDetailsAsync(actor.Id, Arg.Any<CancellationToken>()).Returns(actor);

        var result = await CreateHandler().HandleAsync(
            new GetPurchaseOrderDetailQuery(
                actor.Id,
                shop.Id,
                Guid.NewGuid(),
                Session: PurchaseOrderAccessTestDoubles.Session(actor.Id, shop.Id)),
            CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal(Errors.Shop.MembershipNotFound.Code, result.FirstError.Code);

        await _poRepository.DidNotReceive().GetByShopAndIdAsync(
            Arg.Any<Guid>(),
            Arg.Any<Guid>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenPoBelongsToAnotherShop_ReturnsNotFound()
    {
        var actor = User.CreateWithEmail("staff@test.com", "hash", "S", "U");
        var activeShop = Shop.Create("Active Shop", "Addr", "City", "State", "560001", null, null, null);
        var otherShop = Shop.Create("Other Shop", "Addr", "City", "State", "560002", null, null, null);
        actor.AddShopMembership(ShopMembership.Create(activeShop.Id, actor.Id, ShopRole.Staff, true));

        var po = PurchaseOrder.CreateDraft(otherShop.Id, "PO-2026-000001", null, null, null, null, "other notes");

        _userRepository.GetByIdWithDetailsAsync(actor.Id, Arg.Any<CancellationToken>()).Returns(actor);
        // Stabbing it so that querying by activeShop.Id and po.Id returns null
        _poRepository.GetByShopAndIdAsync(activeShop.Id, po.Id, Arg.Any<CancellationToken>())
            .Returns((PurchaseOrder?)null);

        var result = await CreateHandler().HandleAsync(
            new GetPurchaseOrderDetailQuery(
                actor.Id,
                activeShop.Id,
                po.Id,
                Session: PurchaseOrderAccessTestDoubles.Session(actor.Id, activeShop.Id)),
            CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal(Errors.PurchaseOrder.NotFound.Code, result.FirstError.Code);

        await _poRepository.Received(1).GetByShopAndIdAsync(
            activeShop.Id,
            po.Id,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenItemsLoaded_PopulatesSavedTaxDefaultsIncludingZeroPercentExempt()
    {
        var actor = User.CreateWithEmail("owner@test.com", "hash", "O", "U");
        var shop = Shop.Create("Main", "Addr", "City", "State", "560001", null, null, null);
        actor.AddShopMembership(ShopMembership.Create(shop.Id, actor.Id, ShopRole.Owner, true));

        var taxedItem = Item.Create(shop.Id, "Basmati Rice", null, "Unit", "BC-TAX", true, actor.Id, "1006", 5m);
        var exemptItem = Item.Create(
            shop.Id,
            "Fresh Milk",
            null,
            "Unit",
            "BC-EXEMPT",
            true,
            actor.Id,
            null,
            0m,
            false,
            null,
            GstSupplyClass.Exempt);
        var unclassifiedItem = Item.Create(shop.Id, "New Item", null, "Unit", "BC-NEW", true, actor.Id);

        var po = PurchaseOrder.CreateDraft(shop.Id, "PO-2026-000002", null, null, null, null, null);
        po.AddLine(taxedItem.Id, "Rice PO Line", 10, 100m);
        po.AddLine(exemptItem.Id, "Milk PO Line", 5, 40m);
        po.AddLine(unclassifiedItem.Id, "New PO Line", 2, 25m);

        _userRepository.GetByIdWithDetailsAsync(actor.Id, Arg.Any<CancellationToken>()).Returns(actor);
        _poRepository.GetByShopAndIdAsync(shop.Id, po.Id, Arg.Any<CancellationToken>()).Returns(po);
        _itemRepository
            .GetByIdsAsync(shop.Id, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns([taxedItem, exemptItem, unclassifiedItem]);

        var result = await CreateHandler().HandleAsync(
            new GetPurchaseOrderDetailQuery(actor.Id, shop.Id, po.Id, Session: PurchaseOrderAccessTestDoubles.Session(actor.Id, shop.Id)),
            CancellationToken.None);

        Assert.False(result.IsError);
        var linesByItem = result.Value.Lines.ToDictionary(line => line.ItemId);
        Assert.Equal(5m, linesByItem[taxedItem.Id].DefaultTaxRatePercent);
        Assert.Equal(0m, linesByItem[exemptItem.Id].DefaultTaxRatePercent);
        Assert.Null(linesByItem[unclassifiedItem.Id].DefaultTaxRatePercent);
    }
}
