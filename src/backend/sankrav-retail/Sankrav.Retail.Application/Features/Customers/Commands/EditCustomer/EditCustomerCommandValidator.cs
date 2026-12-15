using FluentValidation;

namespace Sankrav.Retail.Application.Features.Customers.Commands.EditCustomer;

public sealed class EditCustomerCommandValidator : CustomerDetailsValidator<EditCustomerCommand>
{
    public EditCustomerCommandValidator()
    {
        RuleFor(x => x.CustomerId)
            .NotEmpty();

        AddContactRules();

        AddCreditAndGstRules();
    }
}
