using FluentValidation.TestHelper;
using Sankrav.Retail.Application.Features.PurchaseOrders.Commands.CancelPurchaseOrder;

namespace Sankrav.Retail.Application.Unit.Tests.Features.PurchaseOrders.Commands.CancelPurchaseOrder;

public class CancelPurchaseOrderCommandValidatorTests
{
    private readonly CancelPurchaseOrderCommandValidator _validator = new();

    [Fact]
    public void Validate_WhenReasonIsBlank_ReturnsError()
    {
        var command = new CancelPurchaseOrderCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            "   ",
            Session: null);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Reason);
    }

    [Fact]
    public void Validate_WhenReasonExceedsLimit_ReturnsError()
    {
        var command = new CancelPurchaseOrderCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            new string('A', 501),
            Session: null);

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.Reason);
    }

    [Fact]
    public void Validate_WhenReasonIsWithinLimit_ReturnsNoErrors()
    {
        var command = new CancelPurchaseOrderCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            new string('A', 500),
            Session: null);

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }
}
