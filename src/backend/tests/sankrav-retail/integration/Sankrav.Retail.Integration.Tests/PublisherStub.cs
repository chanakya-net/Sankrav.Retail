using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Hosting;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Sankrav.Retail.Integration.Tests;

internal sealed class PublisherStub : HttpMessageHandler
{
    internal const string Address = "https://identity-publisher.sankrav.test:8443";
    internal const string Workload = "retail-api-local";
    internal const string Origin = "https://retail.sankrav.test";
    internal const string Receiver = "https://retail-receiver.sankrav.test";
    internal const string Issuer = "https://accounts.sankrav.test:8443";
    private object? _profile;
    private Dictionary<string, string> _credentials = [];
    internal List<long> Passed { get; } = [];
    internal HttpStatusCode? Failure { get; set; }

    internal void Assign(long generation, string client = "retail-web-local", string product = "retail")
    {
        string[] names =
        [
            "identity--code-redemption--" + client,
            "identity--product-invitation--" + client,
            "identity--status-query--" + product,
            "identity--product-signal--" + product,
            "identity--event-delivery--" + product,
        ];
        _credentials = names.ToDictionary(n => n, _ => Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
        _profile = new
        {
            candidateId = Guid.NewGuid(),
            workload = Workload,
            generation,
            active = generation > 0,
            issuer = Issuer,
            product,
            clientId = client,
            redirectUri = Origin + "/api/identity/callback",
            logoutUri = Origin + "/auth/logout-callback",
            eventEndpoint = Receiver + "/internal/identity/events",
            backchannelLogoutUri = Receiver + "/internal/identity/backchannel-logout",
            scopes = new[] { "openid", "email", "profile" },
            invitations = true,
            eventConfirmation = false,
            versions = _credentials.ToDictionary(p => p.Key, p => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(p.Value)))),
        };
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var uri = request.RequestUri!;
        Assert.Equal(Address, uri.GetLeftPart(UriPartial.Authority));
        if (Failure is { } status)
        {
            return new(status);
        }

        if (uri.AbsolutePath == "/binding")
        {
            return _profile is null ? new(HttpStatusCode.NoContent)
                : new(HttpStatusCode.OK) { Content = JsonContent.Create(new[] { _profile }) };
        }

        if (uri.Segments[^1] != "ack")
        {
            return new(HttpStatusCode.OK) { Content = new StringContent(_credentials[uri.Segments[^1]]) };
        }

        var receipt = await request.Content!.ReadFromJsonAsync<JsonElement>(cancellationToken);
        if (receipt.GetProperty("smoke").ValueKind == JsonValueKind.True)
        {
            Passed.Add(receipt.GetProperty("generation").GetInt64());
        }

        return new(HttpStatusCode.NoContent);
    }

    internal WebApplicationFactory<Program> CreateHost(ApiWebApplicationFactory owner, DirectoryInfo files)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=retail", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var now = DateTimeOffset.UtcNow;
        using var certificate = request.CreateSelfSigned(now.AddHours(-1), now.AddHours(1));
        var pem = Path.Combine(files.FullName, "tls.crt");
        var secret = Path.Combine(files.FullName, "tls.key");
        File.WriteAllText(pem, certificate.ExportCertificatePem());
        File.WriteAllText(secret, key.ExportPkcs8PrivateKeyPem());
        // The account adapter is selected before the test server's ConfigureAppConfiguration callbacks.
        // Supply its early settings in this test's private content root, without changing process-wide variables.
        File.Copy(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), Path.Combine(files.FullName, "appsettings.json"));
        var config = new { Account = new { Publisher = Address, Workload, ClientCertificate = pem, ClientPrivateKey = secret } };
        File.WriteAllText(Path.Combine(files.FullName, "appsettings.Development.json"), JsonSerializer.Serialize(config));
        return owner.WithWebHostBuilder(host =>
        {
            host.UseContentRoot(files.FullName);
            host.ConfigureServices(services =>
            {
                // Advance binding explicitly rather than racing the hosted poller.
                services.Remove(services.Single(d => d.ServiceType == typeof(IHostedService)
                    && d.ImplementationType?.Name == "RuntimeBindingPoller"));
                services.AddHttpClient("SankravBinding").ConfigurePrimaryHttpMessageHandler(() => this);
            });
        });
    }
}
