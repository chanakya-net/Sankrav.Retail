using Microsoft.Extensions.Options;
using Sankrav.Identity.Client;

namespace Sankrav.Retail.Infrastructure.Account;

internal sealed class AccountSettings
{
    public string Issuer { get; set; } = "";
    public string PublicOrigin { get; set; } = "";
    public string ReceiverOrigin { get; set; } = "";
    public string Publisher { get; set; } = "";
    public string Workload { get; set; } = "";
    public string ClientCertificate { get; set; } = "";
    public string ClientPrivateKey { get; set; } = "";
    public bool Assigned => Publisher.Length > 0;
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

    internal const string Callback = "/api/identity/callback";
    internal const string LogoutReturn = "/auth/logout-callback";

    internal static bool RetailClient(string product, string clientId) =>
        product switch
        {
            "sankrav-retail" => clientId == "sankrav-retail-web",
            "retail" => clientId.StartsWith("retail-web-", StringComparison.Ordinal) && clientId.Length > "retail-web-".Length,
            _ => false,
        };

    internal static bool ValidClient(IdentityClientOptions client) =>
        RetailClient(client.Product, client.ClientId) && client.CallbackPath == Callback
        && client.LogoutReturnPath == LogoutReturn && client.CredentialReferences.Invitations is not null
        && client.RequiredMethods.Length == 0 && !client.RequireVerifiedEmail
        && client.Scopes.Length == 3 && client.Scopes.Contains("profile") && client.Scopes.Contains("email")
        && client.StatusFreshnessSeconds == 300 && client.ReceiverOrigin is not null;

    internal bool Valid(bool local)
    {
        if (ReceiverPort is < 1 or > 65535 || RetentionDays is < 8 or > 3650
            || (!local && (PublicOrigin == ReceiverOrigin || string.IsNullOrWhiteSpace(KeyDirectory)
                || !new[] { PublicOrigin, Issuer, ReceiverOrigin }.All(DeploymentOrigin))))
        {
            return false;
        }

        var credentials = Assigned
            ? !string.IsNullOrWhiteSpace(Workload) && Path.IsPathFullyQualified(ClientCertificate)
                && Path.IsPathFullyQualified(ClientPrivateKey) && (local || DeploymentOrigin(Publisher))
            : Path.IsPathFullyQualified(SecretDirectory);
        return credentials && Channels.ContainsKey("android") && Channels.ContainsKey("ios")
            && InvitationLifetimeDays is >= 1 and <= 365
            && Channels.All(c => c.Key.Length is > 0 and < 32 && c.Key.All(char.IsAsciiLetterLower)
                && c.Value.ReturnLink == $"{PublicOrigin}/app-return/{c.Key}");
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
