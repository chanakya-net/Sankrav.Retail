using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Features.Expenses.DTOs;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Expenses.Queries.GetExpenseCategories;

public sealed class GetExpenseCategoriesQueryHandler(IExpenseCategoryRepository expenseCategoryRepository)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<IReadOnlyList<ExpenseCategoryDto>>> Handle(
        GetExpenseCategoriesQuery query,
        CancellationToken cancellationToken)
    {
        var categories = await expenseCategoryRepository.GetByShopAsync(query.ShopId, cancellationToken);

        return categories
            .Select(c => new ExpenseCategoryDto(c.Id, c.Name))
            .ToList();
    }
#pragma warning restore CA1062
}
