using ErrorOr;
using Sankrav.Retail.Application.Common.Operations;
using Sankrav.Retail.Application.Features.Tills;
using Sankrav.Retail.Application.Features.Tills.Services;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using Sankrav.Retail.Infrastructure.Services.Time;
using NSubstitute;

namespace Sankrav.Retail.Application.Unit.Tests.Common.Time;

/// <summary>Shared doubles for handlers that read the business date of the shop they post to.</summary>
internal static class BusinessTestDoubles
{
    /// <summary>A shop repository that answers every id with a default-zone shop.</summary>
    public static IShopRepository AnyShop()
    {
        var repository = Substitute.For<IShopRepository>();
        repository.GetByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<Shop?>(Shop.Create("Main", "Address", "City", "State", "560001", null, null, null)));
        return repository;
    }

    public static ITillSessionPolicy DisabledTillPolicy() => Substitute.For<ITillSessionPolicy>();
    public static TillPostingService DisabledTillPosting()
    {
        var tills = Substitute.For<ITillRepository>();
        tills.LockSettingsReadAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(RowLockOutcome.Acquired);
        return new(tills, AnyShop(), Substitute.For<IBankAccountRepository>(), DisabledTillPolicy(), RealClock());
    }
    public static TillSourceSettlementService DisabledTillSettlement() => new(
        DisabledTillPolicy(),
        DisabledTillPosting(),
        AnyShop(),
        RealClock());

    /// <summary>An operation executor that runs every operation as a first attempt.</summary>
    public static IFinancialOperationExecutor RunningOperations<TResult>()
    {
        var executor = Substitute.For<IFinancialOperationExecutor>();
        executor.ExecuteAsync(
                Arg.Any<FinancialOperationScope>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<Func<CancellationToken, Task<ErrorOr<TResult>>>>(),
                Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<Func<CancellationToken, Task<ErrorOr<TResult>>>>()(call.Arg<CancellationToken>()));
        return executor;
    }

    public static BusinessClock ClockAt(MutableTimeProvider time) => new(time);

    public static BusinessClock RealClock() => new(TimeProvider.System);
}
