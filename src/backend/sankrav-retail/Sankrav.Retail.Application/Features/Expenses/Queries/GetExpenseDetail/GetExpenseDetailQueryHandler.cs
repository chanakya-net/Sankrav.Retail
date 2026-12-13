using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Expenses.DTOs;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Expenses.Queries.GetExpenseDetail;

public sealed class GetExpenseDetailQueryHandler(
    IExpenseRepository expenseRepository,
    IExpenseGstRepository gstRepository)
{
#pragma warning disable CA1062 // An early guard on query would change handler failure order.
    [LicenceAction(LicenceAction.History)]
    public async Task<ErrorOr<ExpenseDto>> Handle(
        GetExpenseDetailQuery query,
        CancellationToken cancellationToken)
    {
        var expense = await expenseRepository.GetByIdAsync(query.ExpenseId, cancellationToken);

        if (expense is null || expense.ShopId != query.ShopId)
        {
            return Errors.Expense.NotFound;
        }

        var gst = await gstRepository.GetAsync(query.ShopId, expense.Id, cancellationToken);
        return ExpenseDtoMapper.Map(expense, expense.Category.Name, gst);
    }
#pragma warning restore CA1062
}
