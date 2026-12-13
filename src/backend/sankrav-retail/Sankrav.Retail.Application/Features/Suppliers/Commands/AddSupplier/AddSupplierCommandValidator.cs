using FluentValidation;
using Sankrav.Retail.Domain.ValueObjects;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Common.Gst;

namespace Sankrav.Retail.Application.Features.Suppliers.Commands.AddSupplier;

internal sealed class AddSupplierCommandValidator : AbstractValidator<AddSupplierCommand>
{
    public AddSupplierCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode(Errors.Supplier.NameRequired.Code)
            .MaximumLength(180);

        RuleFor(x => x.ContactPersonName)
            .MaximumLength(120);

        RuleFor(x => x.ContactPersonPhone)
            .MaximumLength(32)
            .Matches("^\\+?[0-9]{7,15}$")
            .When(x => !string.IsNullOrWhiteSpace(x.ContactPersonPhone))
            .WithErrorCode(Errors.Supplier.ContactPersonPhoneInvalid.Code);

        RuleFor(x => x.ContactPersonPhone)
            .NotEmpty().WithErrorCode(Errors.Customer.PhoneNumberRequired.Code)
            .When(x => x.AlsoAddAsCustomer);

        RuleFor(x => x.Address)
            .NotEmpty().WithErrorCode(Errors.Supplier.AddressRequired.Code)
            .MaximumLength(320);

        RuleFor(x => x.City)
            .NotEmpty().WithErrorCode(Errors.Supplier.CityRequired.Code)
            .MaximumLength(120);

        RuleFor(x => x.Pin)
            .NotEmpty().WithErrorCode(Errors.Supplier.PinRequired.Code)
            .MaximumLength(16);

        RuleFor(x => x).Custom((command, context) =>
        {
            var profile = SupplierGstProfile.Create(
                command.RegistrationType, command.Gstin, command.StateCode, command.Pan, command.LegalName);
            if (profile.IsError)
            {
                PartyGstValidation.AddFailures(context, profile.Errors);
            }
        });
    }
}
