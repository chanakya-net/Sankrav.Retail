using FluentValidation;
using Sankrav.Retail.Application.Common.Errors;

namespace Sankrav.Retail.Application.Features.Shops.Commands.CreateShop;

public sealed class CreateShopCommandValidator : AbstractValidator<CreateShopCommand>
{
    public CreateShopCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithErrorCode("Shop.NameRequired")
            .MaximumLength(120);

        RuleFor(x => x.Address)
            .NotEmpty().WithErrorCode("Shop.AddressRequired")
            .MaximumLength(320);

        RuleFor(x => x.City)
            .NotEmpty().WithErrorCode("Shop.CityRequired")
            .MaximumLength(120);

        RuleFor(x => x.State)
            .NotEmpty().WithErrorCode("Shop.StateRequired")
            .MaximumLength(120);

        RuleFor(x => x.Pincode)
            .NotEmpty().WithErrorCode("Shop.PincodeRequired")
            .MaximumLength(16);

        RuleFor(x => x.ContactPerson)
            .MaximumLength(120);

        RuleFor(x => x.MobileNumber)
            .MaximumLength(32);

        RuleFor(x => x.GstNumber)
            .MaximumLength(20)
            .Must(ShopGstNumberShape.IsEmptyOrWellFormed)
            .WithErrorCode(Errors.Shop.GstNumberInvalid.Code)
            .WithMessage(Errors.Shop.GstNumberInvalid.Description);
    }
}
