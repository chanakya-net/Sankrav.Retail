namespace Sankrav.Retail.Application.Features.Users.Commands.UpdateMyProfile;

public sealed record UpdateMyProfileCommand(
    Guid UserId,
    string Language = "en-IN", long SecurityVersion = -1);
