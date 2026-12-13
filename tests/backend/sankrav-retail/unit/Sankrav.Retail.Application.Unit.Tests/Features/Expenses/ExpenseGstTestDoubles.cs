using Sankrav.Retail.Application.Features.Expenses;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Expenses;

internal static class ExpenseGstTestDoubles
{
    internal static ExpenseGstStager CreateStager() =>
        new(
            Substitute.For<IShopRepository>(),
            Substitute.For<ISupplierRepository>(),
            Substitute.For<IExpenseGstRepository>(),
            Substitute.For<IGstInwardLineRepository>());
}
