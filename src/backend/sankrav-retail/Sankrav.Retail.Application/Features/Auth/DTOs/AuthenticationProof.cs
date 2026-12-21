using Sankrav.Retail.Domain.ValueObjects;

namespace Sankrav.Retail.Application.Features.Auth.DTOs;

public sealed record AuthenticationProof(Guid UserId, AccountSessionProof Binding)
{
    public override string ToString() => nameof(AuthenticationProof);
}

public enum CredentialKind
{
    SankravAccount = 6,
}
