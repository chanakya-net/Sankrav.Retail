using Microsoft.Extensions.Options;
using Sankrav.Identity.Client;

namespace Sankrav.Retail.Infrastructure.Account;

internal sealed class AccountSettings
{
    public string SecretDirectory { get; set; } = "";
    public string KeyDirectory { get; set; } = "";
    public int InvitationLifetimeDays { get; set; } = 7;
    public bool AdmissionPaused { get; set; }
    public int ReceiverPort { get; set; } = 8081;
    public int RetentionDays { get; set; } = 37;
    public Dictionary<string, Channel> Channels { get; set; } = [];

    public sealed class Channel
    {
        public string ReturnLink { get; set; } = "";
    }

    public bool Valid(IdentityClientOptions client, bool local)
    {
        if (client.Product != "retail" || !client.ClientId.StartsWith("retail-web-", StringComparison.Ordinal)
            || client.ClientId.Length == "retail-web-".Length || client.CallbackPath != "/api/identity/callback"
            || client.LogoutReturnPath != "/auth/logout-callback" || client.CredentialReferences.Invitations is null
            || client.RequiredMethods.Length != 0 || !client.RequireVerifiedEmail
            || !client.Scopes.SequenceEqual(["openid", "profile", "email"]) || client.StatusFreshnessSeconds != 300
            || client.ReceiverOrigin is null || ReceiverPort is < 1 or > 65535 || RetentionDays is < 8 or > 3650)
        {
            return false;
        }

        if (!local && (client.PublicOrigin == client.ReceiverOrigin || string.IsNullOrWhiteSpace(KeyDirectory)
            || !new[] { client.PublicOrigin, client.Issuer, client.ReceiverOrigin }.All(DeploymentOrigin)))
        {
            return false;
        }

        return Path.IsPathFullyQualified(SecretDirectory) && Channels.ContainsKey("android") && Channels.ContainsKey("ios")
            && InvitationLifetimeDays is >= 1 and <= 365
            && Channels.All(c => c.Key.Length is > 0 and < 32 && c.Key.All(char.IsAsciiLetterLower)
                && c.Value.ReturnLink == $"{client.PublicOrigin}/app-return/{c.Key}");
    }

    private static bool DeploymentOrigin(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri) && uri.IsDefaultPort
        && !uri.Host.TrimEnd('.').EndsWith(".test", StringComparison.OrdinalIgnoreCase);
}

internal sealed class RetailCredentials(
    AccountSettings settings, IOptions<IdentityClientOptions> options) : IIdentityCredentialSource
{
    public async ValueTask<string> GetAsync(string reference, CancellationToken cancellationToken)
    {
        var names = options.Value.CredentialReferences;
        if (string.IsNullOrWhiteSpace(reference) || reference != Path.GetFileName(reference)
            || !(reference == names.Redemption || reference == names.Invitations || reference == names.Status
                || reference == names.Signals || reference == names.Delivery))
        {
            throw new IdentityClientException("invalid_reference");
        }

        try
        {
            await using var file = File.OpenRead(Path.Combine(settings.SecretDirectory, reference));
            var bytes = new byte[4097];
            var length = await file.ReadAtLeastAsync(bytes, bytes.Length, false, cancellationToken);
            if (length is 0 or > 4096 || bytes.Take(length).Any(b => b is < 33 or > 126))
            {
                throw new IdentityClientException("invalid_credential");
            }

            return System.Text.Encoding.ASCII.GetString(bytes, 0, length);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new IdentityClientException("missing_credential");
        }
    }
}
