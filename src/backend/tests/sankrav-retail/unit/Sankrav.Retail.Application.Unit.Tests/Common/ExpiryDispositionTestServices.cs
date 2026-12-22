using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Application.Common.Licensing;
using Sankrav.Retail.Application.Common.Operations;
using Sankrav.Retail.Application.Common.Posting;
using Sankrav.Retail.Application.Common.Time;
using Sankrav.Retail.Application.Features.Expiry;
using Sankrav.Retail.Application.Features.Inventory.Services;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Domain.ValueObjects;
using NSubstitute;
namespace Sankrav.Retail.Application.Unit.Tests.Common;

internal static class ExpiryDispositionTestServices
{
    public static BatchDispositionService Create(IInventoryBatchRepository batches, IBusinessClock clock)
    {
        var journal = Substitute.For<IBatchDispositionRepository>();
        journal.LockBatchAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => batches.GetByIdAsync(call.ArgAt<Guid>(1), call.ArgAt<CancellationToken>(2)));
        var policies = Substitute.For<IExpiryPolicyRepository>();
        policies.GetEffectiveAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<DateTimeOffset?>(), Arg.Any<CancellationToken>())
            .Returns(new EffectiveExpiryPolicy(ExpiryPolicy.Default, 1, true, true, DateTimeOffset.MinValue));
        return new(journal, policies, Substitute.For<IExpiryPolicyFence>(), Substitute.For<IShopRepository>(), batches,
            new BatchDisposalPoster(
                Substitute.For<IInventoryRepository>(),
                Substitute.For<IStockTransactionRepository>(),
                Substitute.For<IInventoryAdjustmentRepository>(),
            Substitute.For<IInventoryAdjustmentNumberGenerator>()),
            Substitute.For<IFinancialOperationExecutor>(),
            Substitute.For<IPostingPeriodPolicy>(),
            clock,
            Substitute.For<IUnitOfWork>(), Substitute.For<IShopLicenceFence>(), Substitute.For<ILiveSessionAuthority>());
    }
}
