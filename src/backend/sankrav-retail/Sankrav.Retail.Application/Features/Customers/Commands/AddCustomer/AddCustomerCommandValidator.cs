using FluentValidation;
using Sankrav.Retail.Application.Common.Errors;

namespace Sankrav.Retail.Application.Features.Customers.Commands.AddCustomer;

public sealed class AddCustomerCommandValidator : CustomerDetailsValidator<AddCustomerCommand>
{
    public AddCustomerCommandValidator()
    {
        AddContactRules();

        When(x => x.AlsoAddAsSupplier, () =>
        {
            RuleFor(x => x.Address)
                .NotEmpty()
                .WithErrorCode(Errors.Supplier.AddressRequired.Code)
                .WithMessage(Errors.Supplier.AddressRequired.Description);
            RuleFor(x => x.SupplierCity)
                .NotEmpty()
                .WithErrorCode(Errors.Supplier.CityRequired.Code)
                .WithMessage(Errors.Supplier.CityRequired.Description)
                .MaximumLength(120);
            RuleFor(x => x.SupplierPin)
                .NotEmpty()
                .WithErrorCode(Errors.Supplier.PinRequired.Code)
                .WithMessage(Errors.Supplier.PinRequired.Description)
                .MaximumLength(16);
        });

        AddCreditAndGstRules();
    }
}
