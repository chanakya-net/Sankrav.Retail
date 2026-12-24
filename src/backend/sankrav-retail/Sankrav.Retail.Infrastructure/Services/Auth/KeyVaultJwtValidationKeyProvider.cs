using System.Security.Cryptography;
using Azure.Security.KeyVault.Keys;
using Sankrav.Retail.Infrastructure.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Sankrav.Retail.Infrastructure.Services.Auth;

/// <summary>
/// Reuses immutable public keys while periodically checking which versions Key Vault still enables. One refresh runs
/// at a time, outside the lock. It starts before the cached answer expires, so callers with a usable key never wait.
/// </summary>
public sealed class KeyVaultJwtValidationKeyProvider
{
    private const int RefreshAheadDivisor = 10;
    private static readonly TimeSpan MissRefreshInterval = TimeSpan.FromSeconds(30);
    private readonly Lock _gate = new();
    private readonly JwtOptions _options;
    private readonly KeyClient _client;
    private readonly string _keyName;
    private readonly TimeProvider _clock;
    private Dictionary<string, SecurityKey> _enabled = [];
    private Task? _refresh;
    private DateTimeOffset _expiresAt;
    private DateTimeOffset _retryMissAt;

#pragma warning disable CA1062 // An explicit null guard on options would change exception behavior.
    public KeyVaultJwtValidationKeyProvider(IOptions<JwtOptions> options, TimeProvider clock)
        : this(options.Value, clock, CreateClient(options.Value))
    {
    }
#pragma warning restore CA1062

    internal KeyVaultJwtValidationKeyProvider(JwtOptions options, TimeProvider clock, KeyClient client)
    {
        _options = options;
        _clock = clock;
        _client = client;
        _keyName = new Uri(options.KeyVaultKeyId!).AbsolutePath.Trim('/').Split('/')[1];
    }

#pragma warning disable CA1062 // An explicit null guard on securityToken would change exception behavior.
#pragma warning disable IDE0060 // Retain the parameter for caller and signature compatibility.
    public IEnumerable<SecurityKey> Resolve(string token, SecurityToken securityToken, string? kid, TokenValidationParameters parameters)
    {
        // An unverified issuer may rule a key out. Signature, issuer, audience and lifetime validation still govern acceptance.
        if (!string.Equals(securityToken.Issuer, _options.Issuer, StringComparison.Ordinal))
        {
            return [];
        }

        while (true)
        {
            Task refresh;
            bool started;
            lock (_gate)
            {
                var now = _clock.GetUtcNow();
                var expired = now >= _expiresAt;
                var missing = kid is not null && !_enabled.ContainsKey(kid);
                if (!expired && !missing)
                {
                    RefreshAhead(now);
                    return Select(kid);
                }

                if (!expired && _refresh is null && now < _retryMissAt)
                {
                    return [];
                }

                started = _refresh is null;
                refresh = _refresh ?? StartRefresh(now);
            }

            refresh.GetAwaiter().GetResult();
            if (started)
            {
                lock (_gate)
                {
                    return Select(kid);
                }
            }

            // A refresh that was already running may have begun too early for this caller. Decide again.
        }
    }
#pragma warning restore IDE0060
#pragma warning restore CA1062

    private SecurityKey[] Select(string? kid)
    {
        if (kid is null)
        {
            return [.. _enabled.Values];
        }

        return _enabled.TryGetValue(kid, out var key) ? [key] : [];
    }

    private void RefreshAhead(DateTimeOffset now)
    {
        var lead = _options.SigningKeyRefreshInterval / RefreshAheadDivisor;
        if (_refresh is null && now >= _expiresAt - lead && now >= _retryMissAt)
        {
            StartRefresh(now);
        }
    }

    /// <summary>Call under the lock. The refresh has its own thread, so no caller's cancellation or thread starvation stops it.</summary>
    private Task StartRefresh(DateTimeOffset now)
    {
        _retryMissAt = now + MissRefreshInterval;
        var cached = _enabled;
        var refresh = Task.Factory.StartNew(
            () => Refresh(cached, now),
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        // Nobody waits for a refresh that started ahead of expiry. If it fails, the cached keys stay valid until they
        // expire, and callers after that see the failure of their own attempt.
        _ = refresh.ContinueWith(
            static failed => _ = failed.Exception,
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
        _refresh = refresh;
        return refresh;
    }

    private void Refresh(Dictionary<string, SecurityKey> cached, DateTimeOffset startedAt)
    {
        Dictionary<string, SecurityKey>? enabled = null;
        try
        {
            enabled = ReadEnabledKeys(cached);
        }
        finally
        {
            lock (_gate)
            {
                _refresh = null;
                if (enabled is not null)
                {
                    _enabled = enabled;
                    _expiresAt = startedAt + _options.SigningKeyRefreshInterval;
                }
            }
        }
    }

    private Dictionary<string, SecurityKey> ReadEnabledKeys(Dictionary<string, SecurityKey> known)
    {
        Dictionary<string, SecurityKey> enabled = [];
        foreach (var properties in _client.GetPropertiesOfKeyVersions(_keyName))
        {
            if (properties.Enabled == true)
            {
                var version = properties.Version;
                enabled.Add(version, known.TryGetValue(version, out var cached) ? cached : ReadPublicKey(version));
            }
        }
        return enabled;
    }

    private RsaSecurityKey ReadPublicKey(string version)
    {
        if (_options.ValidationPublicKeys.TryGetValue(version, out var pem))
        {
            var fields = PemEncoding.Find(pem);
            if (!pem.AsSpan(fields.Label).SequenceEqual("PUBLIC KEY"))
            {
                throw new CryptographicException("JWT verification requires a public key PEM.");
            }

            using var rsa = RSA.Create();
            rsa.ImportSubjectPublicKeyInfo(Convert.FromBase64String(pem[fields.Base64Data]), out _);
            return new RsaSecurityKey(rsa.ExportParameters(false)) { KeyId = version };
        }

        using var vaultKey = _client.GetKey(_keyName, version).Value.Key.ToRSA();
        return new RsaSecurityKey(vaultKey.ExportParameters(false)) { KeyId = version };
    }

    private static KeyClient CreateClient(JwtOptions options)
    {
        var uri = new Uri(options.KeyVaultKeyId!);
        return new KeyClient(new Uri(uri.GetLeftPart(UriPartial.Authority)), AzureCredentials.Create(options.ManagedIdentityClientId));
    }
}
