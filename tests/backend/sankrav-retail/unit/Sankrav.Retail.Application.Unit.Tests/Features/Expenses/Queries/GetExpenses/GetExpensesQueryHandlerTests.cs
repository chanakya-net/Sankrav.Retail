using Sankrav.Retail.Application.Features.Expenses.Queries.GetExpenses;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Expenses.Queries.GetExpenses;

public class GetExpensesQueryHandlerTests
{
    private readonly IExpenseRepository _expenseRepository = Substitute.For<IExpenseRepository>();

    private GetExpensesQueryHandler CreateHandler() => new(_expenseRepository);

    [Theory]
    [InlineData(" active ", ExpenseStatusFilter.Active)]
    [InlineData("VoIdEd", ExpenseStatusFilter.Voided)]
    [InlineData(null, ExpenseStatusFilter.All)]
    public async Task Handle_ForwardsNamedStatus(string? status, ExpenseStatusFilter expected)
    {
        var shopId = Guid.NewGuid();
        _expenseRepository.GetPagedByShopAsync(shopId, "rent", expected, 2, 10, Arg.Any<CancellationToken>())
            .Returns((Array.Empty<Expense>(), 0));
        await CreateHandler().Handle(new GetExpensesQuery(Guid.NewGuid(), shopId, "rent", 2, 10, status), CancellationToken.None);
        await _expenseRepository.Received(1).GetPagedByShopAsync(shopId, "rent", expected, 2, 10, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ReturnsPaginatedList()
    {
        var shopId = Guid.NewGuid();
        var category = ExpenseCategory.Create(shopId, "Rent", DateTimeOffset.UtcNow);
        var expense = Expense.Create(shopId, category.Id, 500m, "Landlord", null, new DateOnly(2026, 4, 1), Guid.NewGuid());
        typeof(Expense).GetProperty("Category")!.SetValue(expense, category);

        _expenseRepository.GetPagedByShopAsync(shopId, null, ExpenseStatusFilter.All, 1, 20, Arg.Any<CancellationToken>())
            .Returns(([expense], 1));

        var result = await CreateHandler().Handle(new GetExpensesQuery(Guid.NewGuid(), shopId, null, 1, 20), CancellationToken.None);

        Assert.False(result.IsError);
        var paymentItem = Assert.Single(result.Value.Items);
        Assert.Equal(1, result.Value.TotalCount);
        Assert.Equal(500m, paymentItem.Amount);
    }
}
