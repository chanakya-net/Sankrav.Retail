using Sankrav.Retail.Application.Common.Licensing;
using ErrorOr;
using Sankrav.Retail.Application.Common.Errors;
using Sankrav.Retail.Application.Features.Auth.DTOs;
using Sankrav.Retail.Domain.Interfaces;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Users.Commands.UpdateMyProfile;

public sealed class UpdateMyProfileCommandHandler(
    IUserRepository userRepository,
    IUnitOfWork unitOfWork)
{
#pragma warning disable CA1062 // An early guard on command would change handler failure order.
    [LicenceAction(LicenceAction.Authentication)]
    public async Task<ErrorOr<UserDto>> HandleAsync(
        UpdateMyProfileCommand command,
        CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByIdWithDetailsAsync(command.UserId, cancellationToken);
        if (user is null)
        {
            return Errors.Auth.UserNotFound;
        }

        if (user.SecurityVersion != command.SecurityVersion || !user.IsLoginEnabled)
        {
            return Errors.Auth.SessionInvalidated;
        }

        user.SetLanguage(command.Language);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new UserDto(user.Id, user.Email, user.PhoneNumber, user.FirstName, user.LastName, user.Language);
    }
#pragma warning restore CA1062
}
