using Sankrav.Retail.Application.Common.Interfaces;
using Sankrav.Retail.Shared.Security;

namespace Sankrav.Retail.Infrastructure.Services.Auth;

internal sealed class BcryptPasswordHasher(IPasswordHashing passwords) : IPasswordHasher
{
    public string Hash(string password) => passwords.Hash(password);

    public bool Verify(string password, string hash) => passwords.Verify(password, hash);
}
