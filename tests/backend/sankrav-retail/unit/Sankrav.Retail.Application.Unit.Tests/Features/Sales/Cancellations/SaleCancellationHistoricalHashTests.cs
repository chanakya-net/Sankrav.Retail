using Sankrav.Retail.Application.Features.Expiry;
using Sankrav.Retail.Application.Unit.Tests.Common;
using ErrorOr;
using Sankrav.Retail.Application.Common.Operations;
using Sankrav.Retail.Application.Common.Time;
using Sankrav.Retail.Application.Common.Posting;
using Sankrav.Retail.Application.Features.Sales.DTOs;
using Sankrav.Retail.Application.Features.Sales.Services.Cancellations;
using Sankrav.Retail.Application.Features.Tills;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using NSubstitute;
using Wolverine;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Sales.Cancellations;

public sealed class SaleCancellationHistoricalHashTests
{
#pragma warning disable CA1506 // Keep the existing fixture, setup and assertions together.
    [Fact]
    public async Task AbsentTill_PinsOriginalHistoricalCancellationCanonicalHash()
#pragma warning restore CA1506
    {
        // Canonical fixture from fad87708 SaleCancellationService.CancelAsync (before till fields):
        // {"saleId":"11111111-2222-3333-4444-555555555555","expectedVersion":42,"reason":"Mistaken
        // entry","goodsRecoveredConfirmed":true,"cashRefundConfirmed":true}
        var saleId = Guid.Parse("11111111-2222-3333-4444-555555555555");
        var actor = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        var shop = Shop.Create("Historical", "Address", "City", "State", "560001", null, null, null);
        var shops = Substitute.For<IShopRepository>();
        shops.GetActiveRoleAsync(actor, shop.Id, Arg.Any<CancellationToken>()).Returns(ShopRole.Owner);
        shops.GetByIdAsync(shop.Id, Arg.Any<CancellationToken>()).Returns(shop);
        var sales = Substitute.For<ISaleRepository>();
        sales.ExistsAsync(shop.Id, saleId, Arg.Any<CancellationToken>()).Returns(true);
        var executor = Substitute.For<IFinancialOperationExecutor>();
        string? captured = null;
        executor.ExecuteAsync(Arg.Any<FinancialOperationScope>(), actor, saleId, Arg.Any<string>(),
            Arg.Any<Func<CancellationToken, Task<ErrorOr<SaleCancellationDto>>>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                captured = call.ArgAt<string>(3);
                return Task.FromResult<ErrorOr<SaleCancellationDto>>(Error.Conflict("Fixture.Replay", "Captured original request"));
            });
        var service = new SaleCancellationService(
            shops,
            sales,
            null!,
            Substitute.For<ISaleCancellationRollout>(),
            Substitute.For<IBusinessClock>(),
            Substitute.For<IPostingPeriodPolicy>(),
            executor,
            new SaleCancellationStockRestorer(Substitute.For<IInventoryBatchRepository>(), Substitute.For<IInventoryRepository>(),
            Substitute.For<IStockTransactionRepository>(),
            null!),
            new SaleCancellationRecorder(
                sales,
                Substitute.For<ICustomerLedgerEntryRepository>(),
                Substitute.For<ISaleCancellationRepository>()),
            Substitute.For<IUnitOfWork>(),
            Substitute.For<IMessageBus>(),
            Substitute.For<ITillPostingService>(),
            Substitute.For<IExpiryPolicyFence>());
        await service.CancelAsync(actor, shop.Id, saleId, new("historical-key", 42, "  Mistaken entry  ", true, true), default);
        Assert.Equal("B3CDB6C23D66D110185D41A989E792BF3C66FA10B608314CEAEB4F40E66B2A03", captured);
    }
}
