using FluentValidation;

namespace Sankrav.Retail.Application.Features.Customers.Queries.SearchCustomers;

internal sealed class SearchCustomersQueryValidator : AbstractValidator<SearchCustomersQuery>
{
    public SearchCustomersQueryValidator()
    {
        RuleFor(x => x.Search).MaximumLength(200);
    }
}
