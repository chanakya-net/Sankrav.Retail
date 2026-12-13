namespace Sankrav.Retail.Application.Features.Tills;

public sealed record TillPostingContext(Guid SessionId, string? OverrideReason = null);
