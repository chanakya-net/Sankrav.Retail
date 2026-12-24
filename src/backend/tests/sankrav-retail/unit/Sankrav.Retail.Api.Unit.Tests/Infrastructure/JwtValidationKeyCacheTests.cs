using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using Azure;
using Azure.Security.KeyVault.Keys;
using Sankrav.Retail.Infrastructure.Options;
using Sankrav.Retail.Infrastructure.Services.Auth;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;

namespace Sankrav.Retail.Api.Unit.Tests.Infrastructure;

public sealed class JwtValidationKeyCacheTests
{
    private const string KeyName = "jwt-signing";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly KeyClient _vault = Substitute.For<KeyClient>();
    private readonly Clock _clock = new();

    [Fact]
    public void ValidationUsesInjectedPublicKeyAndRechecksEnabledVersions()
    {
        using var rsa = RSA.Create(2048);
        var options = new JwtOptions
        {
            Issuer = "merchant",
            KeyVaultKeyId = "https://vault.test/keys/" + KeyName,
            ValidationPublicKeys = new() { ["first"] = rsa.ExportSubjectPublicKeyInfoPem() },
        };
        var provider = new KeyVaultJwtValidationKeyProvider(options, _clock, _vault);
        var token = new JwtSecurityToken(issuer: options.Issuer);
        var peer = new JwtSecurityToken(issuer: "sankrav-retail-licensing-entitlements");
        Assert.Empty(provider.Resolve("", peer, "foreign", new()));
        _vault.DidNotReceiveWithAnyArgs().GetPropertiesOfKeyVersions(default!);

        SetVersions(Properties("first"));
        var key = Assert.IsType<RsaSecurityKey>(Assert.Single(provider.Resolve("", token, "first", new())));
        Assert.Equal(rsa.ExportParameters(false).Modulus, key.Parameters.Modulus);
        Assert.Empty(provider.Resolve("", token, "unknown", new()));
        _vault.Received(1).GetPropertiesOfKeyVersions(KeyName);
        _vault.DidNotReceiveWithAnyArgs().GetKey(default!);

        using var rotated = RSA.Create(2048);
        var next = Properties("next");
        _vault.GetKey(KeyName, "next").Returns(Response.FromValue(
            KeyModelFactory.KeyVaultKey(next, new Azure.Security.KeyVault.Keys.JsonWebKey(rotated, false)),
            Substitute.For<Response>()));
        SetVersions(Properties("first"), next);
        _clock.Now += TimeSpan.FromMinutes(1);
        Assert.Equal("next", Assert.Single(provider.Resolve("", token, "next", new())).KeyId);
        Assert.Single(provider.Resolve("", token, "first", new()));

        var disabled = Properties("first");
        disabled.Enabled = false;
        SetVersions(disabled, next);
        _clock.Now += options.SigningKeyRefreshInterval;
        Assert.Empty(provider.Resolve("", token, "first", new()));
        Assert.Single(provider.Resolve("", token, "next", new()));
        _vault.Received(1).GetKey(KeyName, "next");
    }

    [Fact]
    public async Task BearerValidationAcceptsOnlyTokensSignedByTheEnabledKey()
    {
        using var rsa = RSA.Create(2048);
        using var other = RSA.Create(2048);
        var options = new JwtOptions
        {
            Issuer = "merchant",
            KeyVaultKeyId = "https://vault.test/keys/" + KeyName,
            ValidationPublicKeys = new() { ["first"] = rsa.ExportSubjectPublicKeyInfoPem() },
        };
        SetVersions(Properties("first"));
        var provider = new KeyVaultJwtValidationKeyProvider(options, _clock, _vault);
        var validation = new TokenValidationParameters
        {
            ValidIssuer = options.Issuer,
            ValidAudience = "merchant-api",
            ValidateIssuerSigningKey = true,
            IssuerSigningKeyResolver = provider.Resolve,
        };
        var handler = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler();
        string Issue(RSA signer) => handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = validation.ValidAudience,
            SigningCredentials = new SigningCredentials(new RsaSecurityKey(signer) { KeyId = "first" }, SecurityAlgorithms.RsaSha256),
        });

        Assert.True((await handler.ValidateTokenAsync(Issue(rsa), validation)).IsValid);
        Assert.False((await handler.ValidateTokenAsync(Issue(other), validation)).IsValid);
        _vault.Received(1).GetPropertiesOfKeyVersions(KeyName);
        _vault.DidNotReceiveWithAnyArgs().GetKey(default!);
    }

    [Fact]
    public async Task CachedKey_IsServedWhileKeyVaultIsSlow_ThenTheRefreshApplies()
    {
        using var rsa = RSA.Create(2048);
        var (provider, options) = CreateSut(rsa);
        SetVersions(Properties("first"));
        Assert.Single(Resolve(provider, "first"));
        using var vaultAnswers = new ManualResetEventSlim();
        var disabled = Properties("first");
        disabled.Enabled = false;
        SetVersions(() => vaultAnswers.Wait(Patience), disabled);

        _clock.Now += options.SigningKeyRefreshInterval - TimeSpan.FromMinutes(1);
        try
        {
            var callers = Enumerable.Range(0, 4).Select(_ => Task.Run(() => Resolve(provider, "first"), Ct)).ToArray();
            Assert.All(await Task.WhenAll(callers).WaitAsync(Patience / 4, Ct), keys => Assert.Single(keys));
        }
        finally
        {
            vaultAnswers.Set();
        }

        Assert.True(SpinWait.SpinUntil(() => Resolve(provider, "first").Length == 0, Patience));
        _vault.Received(2).GetPropertiesOfKeyVersions(KeyName);
    }

    [Fact]
    public async Task ExpiredKeys_AreWithheldAndConcurrentCallersShareOneRefresh()
    {
        using var rsa = RSA.Create(2048);
        var (provider, options) = CreateSut(rsa);
        SetVersions(Properties("first"));
        Assert.Single(Resolve(provider, "first"));
        using var vaultAnswers = new ManualResetEventSlim();
        SetVersions(() => vaultAnswers.Wait(Patience), Properties("first"));

        _clock.Now += options.SigningKeyRefreshInterval;
        var callers = Enumerable.Range(0, 4)
            .Select(_ => Task.Factory.StartNew(
                () => Resolve(provider, "first"), Ct, TaskCreationOptions.LongRunning, TaskScheduler.Default))
            .ToArray();
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(200), Ct);
            Assert.All(callers, caller => Assert.False(caller.IsCompleted));
        }
        finally
        {
            vaultAnswers.Set();
        }

        Assert.All(await Task.WhenAll(callers).WaitAsync(Patience, Ct), keys => Assert.Single(keys));
        _vault.Received(2).GetPropertiesOfKeyVersions(KeyName);
    }

    [Fact]
    public async Task UnknownKeyLookup_DoesNotHoldUpAKnownKey()
    {
        using var rsa = RSA.Create(2048);
        var (provider, _) = CreateSut(rsa);
        SetVersions(Properties("first"));
        Assert.Single(Resolve(provider, "first"));
        using var vaultAnswers = new ManualResetEventSlim();
        using var vaultCalled = new ManualResetEventSlim();
        SetVersions(
            () =>
            {
                vaultCalled.Set();
                vaultAnswers.Wait(Patience);
            },
            Properties("first"));

        _clock.Now += TimeSpan.FromMinutes(1);
        var unknown = Task.Run(() => Resolve(provider, "unknown"), Ct);
        try
        {
            Assert.True(vaultCalled.Wait(Patience, Ct));
            Assert.Single(await Task.Run(() => Resolve(provider, "first"), Ct).WaitAsync(Patience / 4, Ct));
            Assert.False(unknown.IsCompleted);
        }
        finally
        {
            vaultAnswers.Set();
        }

        Assert.Empty(await unknown.WaitAsync(Patience, Ct));
        Assert.Empty(Resolve(provider, "another"));
        _vault.Received(2).GetPropertiesOfKeyVersions(KeyName);
    }

    [Fact]
    public void FailedRefresh_KeepsKeysOnlyUntilTheyExpire_AndRecoversAtOnce()
    {
        using var rsa = RSA.Create(2048);
        var (provider, options) = CreateSut(rsa);
        SetVersions(Properties("first"));
        Assert.Single(Resolve(provider, "first"));
        var attempts = 0;
        var unavailable = true;
        SetVersions(
            () =>
            {
                Interlocked.Increment(ref attempts);
                if (Volatile.Read(ref unavailable))
                {
                    throw new RequestFailedException("Vault is unavailable.");
                }
            },
            Properties("first"));

        _clock.Now += options.SigningKeyRefreshInterval - TimeSpan.FromMinutes(1);
        Assert.Single(Resolve(provider, "first"));
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref attempts) == 1, Patience));
        Assert.Single(Resolve(provider, "first"));
        Assert.Equal(1, Volatile.Read(ref attempts));

        _clock.Now += TimeSpan.FromMinutes(1);
        Assert.Throws<RequestFailedException>(() => Resolve(provider, "first"));
        Volatile.Write(ref unavailable, false);
        Assert.Single(Resolve(provider, "first"));
    }

    private (KeyVaultJwtValidationKeyProvider Provider, JwtOptions Options) CreateSut(RSA first)
    {
        var options = new JwtOptions
        {
            Issuer = "merchant",
            KeyVaultKeyId = "https://vault.test/keys/" + KeyName,
            ValidationPublicKeys = new() { ["first"] = first.ExportSubjectPublicKeyInfoPem() },
        };
        return (new KeyVaultJwtValidationKeyProvider(options, _clock, _vault), options);
    }

    private static SecurityKey[] Resolve(KeyVaultJwtValidationKeyProvider provider, string kid) =>
        provider.Resolve("", new JwtSecurityToken(issuer: "merchant"), kid, new()).ToArray();

    private void SetVersions(Action beforeAnswer, params KeyProperties[] versions)
    {
        var page = Page<KeyProperties>.FromValues(versions, null, Substitute.For<Response>());
        _vault.GetPropertiesOfKeyVersions(KeyName).Returns(_ =>
        {
            beforeAnswer();
            return Pageable<KeyProperties>.FromPages([page]);
        });
    }

    private void SetVersions(params KeyProperties[] versions)
    {
        var page = Page<KeyProperties>.FromValues(versions, null, Substitute.For<Response>());
        _vault.GetPropertiesOfKeyVersions(KeyName).Returns(Pageable<KeyProperties>.FromPages([page]));
    }

    private static KeyProperties Properties(string version)
    {
        var vault = new Uri("https://vault.test");
        var properties = KeyModelFactory.KeyProperties(new Uri(vault, "/keys/" + KeyName + "/" + version),
            vault, KeyName, version, false, null, null, null, null);
        properties.Enabled = true;
        return properties;
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
