using Sankrav.Retail.Application.Features.Tills.Commands.OpenPersonalTill;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Tills;

public sealed class OpenPersonalTillCommandValidatorTests
{
    private readonly OpenPersonalTillCommandValidator _validator = new();

    [Fact]
    public void ValidCommand_PassesValidation()
    {
        var command = new OpenPersonalTillCommand(Guid.NewGuid(), Guid.NewGuid(), "Counter 1", 0m, "op-key-1");

        var result = _validator.Validate(command);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankName_FailsValidation(string name)
    {
        var command = new OpenPersonalTillCommand(Guid.NewGuid(), Guid.NewGuid(), name, 100m, "op-key-1");

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(OpenPersonalTillCommand.Name));
    }

    [Fact]
    public void NameLongerThan100Characters_FailsValidation()
    {
        var command = new OpenPersonalTillCommand(Guid.NewGuid(), Guid.NewGuid(), new string('A', 101), 100m, "op-key-1");

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(OpenPersonalTillCommand.Name));
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(10.123)]
    public void InvalidOpeningFloat_FailsValidation(decimal openingFloat)
    {
        var command = new OpenPersonalTillCommand(Guid.NewGuid(), Guid.NewGuid(), "Counter 1", openingFloat, "op-key-1");

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(OpenPersonalTillCommand.OpeningFloat));
    }

    [Fact]
    public void MissingIdentifiersOrOverlongOperationKey_FailsValidation()
    {
        var command = new OpenPersonalTillCommand(Guid.Empty, Guid.Empty, "Counter 1", 0m, new string('k', 129));

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(OpenPersonalTillCommand.ShopId));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(OpenPersonalTillCommand.ActorUserId));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(OpenPersonalTillCommand.OperationKey));
    }
}
