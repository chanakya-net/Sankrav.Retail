using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Users.Commands.UpdateMyProfile;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;
using NSubstitute;

namespace Sankrav.Retail.Application.Unit.Tests.Features.Users.Commands.UpdateMyProfile;

public class UpdateMyProfileCommandHandlerTests
{
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly UpdateMyProfileCommandHandler _handler;

    public UpdateMyProfileCommandHandlerTests()
    {
        _handler = new UpdateMyProfileCommandHandler(_userRepository, _unitOfWork);
    }

    [Fact]
    public async Task HandleAsync_UserNotFound_ReturnsNotFoundError()
    {
        var command = new UpdateMyProfileCommand(Guid.NewGuid(), SecurityVersion: 0);
        _userRepository.GetByIdWithDetailsAsync(command.UserId, Arg.Any<CancellationToken>()).Returns((User?)null);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Contains(result.Errors, e => e.Code == Errors.Auth.UserNotFound.Code);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, -1)]
    public async Task StaleOrDisabledCannotUpdateLanguage(bool enabled, long version)
    {
        var user = User.FromAccount("member@test.com", "Test Member");
        user.SetLoginEnabled(enabled);
        _userRepository.GetByIdWithDetailsAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var result = await _handler.HandleAsync(new(user.Id, "hi-IN", version), CancellationToken.None);

        Assert.Equal(Errors.Auth.SessionInvalidated.Code, result.FirstError.Code);
        Assert.Equal("en-IN", user.Language);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdatesOnlyLanguageAndReturnsAccountProfile()
    {
        var user = User.FromAccount("current@test.com", "First Last");
        var command = new UpdateMyProfileCommand(user.Id, "hi-IN", user.SecurityVersion);
        _userRepository.GetByIdWithDetailsAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var result = await _handler.HandleAsync(command, CancellationToken.None);

        Assert.False(result.IsError);
        Assert.Equal("current@test.com", result.Value.Email);
        Assert.Equal("First", result.Value.FirstName);
        Assert.Equal("Last", result.Value.LastName);
        Assert.Equal("hi-IN", result.Value.Language);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
