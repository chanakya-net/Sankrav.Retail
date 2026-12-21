namespace Sankrav.Retail.Application.Features.Users.DTOs;

public sealed record ShopInvitationDto(
    Guid InvitationId,
    Guid ShopId,
    string? MaskedEmail,
    string DeliveryState,
    string Role,
    string Status,
    DateTimeOffset ExpiresAt,
    DateTimeOffset CreatedAt);
