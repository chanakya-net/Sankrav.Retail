using FluentValidation;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Domain.Entities;

namespace Sankrav.Retail.Application.Features.Customers.Commands.RecordCustomerPayment;

public sealed class RecordCustomerPaymentCommandValidator : AbstractValidator<RecordCustomerPaymentCommand>
{
    public RecordCustomerPaymentCommandValidator()
    {
        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .WithErrorCode(Errors.Customer.PaymentAmountMustBePositive.Code)
            .WithMessage(Errors.Customer.PaymentAmountMustBePositive.Description);

        RuleFor(x => x.PaymentDate)
            .NotEqual(default(DateOnly))
            .WithErrorCode(Errors.Customer.PaymentDateRequired.Code)
            .WithMessage(Errors.Customer.PaymentDateRequired.Description);

        RuleFor(x => x.Notes)
            .MaximumLength(255)
            .WithErrorCode(Errors.Customer.PaymentNotesTooLong.Code)
            .WithMessage(Errors.Customer.PaymentNotesTooLong.Description);

        RuleFor(x => x.Amount)
            .Must(amount => decimal.Round(amount, 2) == amount)
            .WithErrorCode(Errors.Payment.AmountInvalid.Code)
            .WithMessage(Errors.Payment.AmountInvalid.Description);

        RuleFor(x => x.Method)
            .Must(method => method is null || Enum.IsDefined(method.Value))
            .WithErrorCode(Errors.Payment.MethodInvalid.Code)
            .WithMessage(Errors.Payment.MethodInvalid.Description);

        RuleFor(x => x.ExternalReference)
            .MaximumLength(PaymentReceipt.MaxExternalReferenceLength)
            .WithErrorCode(Errors.Payment.ReferenceTooLong.Code)
            .WithMessage(Errors.Payment.ReferenceTooLong.Description);

        RuleForEach(x => x.Allocations)
            .Must(a => a.Amount > 0m && decimal.Round(a.Amount, 2) == a.Amount)
            .WithErrorCode(Errors.Payment.AllocationAmountInvalid.Code)
            .WithMessage(Errors.Payment.AllocationAmountInvalid.Description);

        RuleFor(x => x.OperationKey)
            .Must(key => !string.IsNullOrWhiteSpace(key))
            .WithErrorCode(Errors.Payment.OperationKeyRequired.Code)
            .WithMessage(Errors.Payment.OperationKeyRequired.Description)
            .Must(key => key is null || key.Trim().Length <= OperationReceipt.MaxKeyLength)
            .WithErrorCode(Errors.Operation.InvalidKey.Code)
            .WithMessage(Errors.Operation.InvalidKey.Description);
    }
}
