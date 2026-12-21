using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Security;

namespace Sankrav.Retail.Application.Common.Security;

/// <summary>Merchant refresh-credential format, shared across issuance, lookup and revocation.</summary>
public static class RefreshTokenSecrets
{
    private static readonly OpaqueTokenPrimitives Primitives = new();

    public static OpaqueTokenV1 Create()
    {
        var token = NewToken();
        return new OpaqueTokenV1(token, Hash(token));
    }

    public static string NewToken() => Primitives.NewToken();

    // Devices may retain SHA256(token) solely to retry offline sign-out. Never accept the
    // database lookup value as that capability, even if a backup is exposed.
    public static string Hash(string token) => LookupHash(Primitives.Hash(token));

    public static string LookupHash(string revocationDigest) => Primitives.Hash("retail:refresh:" + revocationDigest);
}
