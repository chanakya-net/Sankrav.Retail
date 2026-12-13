using Sankrav.Retail.Application.Unit.Tests.Features.Shops;
using ErrorOr;
using Sankrav.Retail.Application.Features.BankAccounts.Commands.DeleteBankAccount;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Sankrav.Retail.Application.Unit.Tests.Features.BankAccounts.Commands.DeleteBankAccount;

public class DeleteBankAccountCommandHandlerTests
{
    private readonly IBankAccountRepository _bankAccountRepository = Substitute.For<IBankAccountRepository>();
    private readonly ShopSetupAccessFixture _setup = new();
    private IUnitOfWork _unitOfWork => _setup.UnitOfWork;

    [Fact]
    public async Task HandleAsync_WithValidId_DeletesBankAccount()
    {
        var shopId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        var existingAccount = BankAccount.Create(shopId, "Bank", "Acc", BankAccountType.Savings, null, null);

        _bankAccountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(existingAccount);

        var handler = new DeleteBankAccountCommandHandler(_bankAccountRepository, _setup.Access);

        var result = await handler.HandleAsync(
            new DeleteBankAccountCommand(accountId, shopId) { Session = _setup.Owner(shopId) },
            CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal(Result.Deleted, result.Value);

        _bankAccountRepository.Received(1).Remove(existingAccount);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task HandleAsync_WhenAccountNotFound_ReturnsNotFoundError()
    {
        var shopId = Guid.NewGuid();
        var accountId = Guid.NewGuid();
        _bankAccountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns((BankAccount?)null);

        var handler = new DeleteBankAccountCommandHandler(_bankAccountRepository, _setup.Access);

        var result = await handler.HandleAsync(
            new DeleteBankAccountCommand(accountId, shopId) { Session = _setup.Owner(shopId) },
            CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal("BankAccount.NotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task HandleAsync_WhenAccountBelongsToDifferentShop_ReturnsNotFoundError()
    {
        var accountId = Guid.NewGuid();
        var actualShopId = Guid.NewGuid();
        var wrongShopId = Guid.NewGuid();
        var existingAccount = BankAccount.Create(actualShopId, "Bank", "Acc", BankAccountType.Savings, null, null);
        typeof(BankAccount).GetProperty("Id")?.SetValue(existingAccount, accountId);

        _bankAccountRepository.GetByIdAsync(accountId, Arg.Any<CancellationToken>()).Returns(existingAccount);

        var handler = new DeleteBankAccountCommandHandler(_bankAccountRepository, _setup.Access);

        var result = await handler.HandleAsync(
            new DeleteBankAccountCommand(accountId, wrongShopId) { Session = _setup.Owner(wrongShopId) },
            CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal("BankAccount.NotFound", result.FirstError.Code);
    }
}
