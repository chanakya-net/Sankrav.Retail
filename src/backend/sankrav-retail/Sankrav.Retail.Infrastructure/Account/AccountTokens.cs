using System.Buffers.Text;
using System.Security.Cryptography;
using Sankrav.Retail.Application.Common.Security;

namespace Sankrav.Retail.Infrastructure.Account;

internal static class AccountTokens
{
    internal static string HashToken(string token) => RefreshTokenSecrets.Hash(token);

    internal static (string Plaintext, string Hash) CreateToken(int length)
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(length));
        return (token, HashToken(token));
    }
}
