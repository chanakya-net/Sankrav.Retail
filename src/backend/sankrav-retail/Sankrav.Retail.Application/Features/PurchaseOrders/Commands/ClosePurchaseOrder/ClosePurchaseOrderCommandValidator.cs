using FluentValidation;
using Sankrav.Retail.Application.Common.Errors;

namespace Sankrav.Retail.Application.Features.PurchaseOrders.Commands.ClosePurchaseOrder;

internal sealed class ClosePurchaseOrderCommandValidator : AbstractValidator<ClosePurchaseOrderCommand>
{
    public ClosePurchaseOrderCommandValidator()
    {
        RuleFor(c => c.PurchaseOrderId).NotEmpty();
        RuleFor(c => c.Reason)
            .NotEmpty()
            .WithErrorCode(Errors.PurchaseOrder.CloseReasonRequired.Code)
            .WithMessage(Errors.PurchaseOrder.CloseReasonRequired.Description)
            .MaximumLength(500);
    }
}
