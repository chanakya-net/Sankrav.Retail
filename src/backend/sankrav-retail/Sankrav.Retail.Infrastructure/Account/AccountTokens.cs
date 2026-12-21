using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Sankrav.Retail.Infrastructure.Account;

internal static class AccountTokens
{
    internal static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    internal static (string Plaintext, string Hash) CreateToken(int length)
    {
        var token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(length));
        return (token, HashToken(token));
    }
}
