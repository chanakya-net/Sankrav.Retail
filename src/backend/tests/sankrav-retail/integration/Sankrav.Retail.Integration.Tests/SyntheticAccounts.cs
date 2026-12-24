using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Sankrav.Retail.Infrastructure.Account;
using Sankrav.Identity.Client;
using Sankrav.Identity.Contracts;

namespace Sankrav.Retail.Integration.Tests;

internal enum BrowserFlow { Web, App, SharedApp, GuidedWeb, GuidedApp }

/// <summary>Only the remote account service is simulated. Browser attempts, CSRF, admission and storage run in Retail.</summary>
public sealed class SyntheticAccounts(TimeProvider clock) : IIdentityProtocolClient, IProductIdentityClient, IInvitationClient
{
    private const string Issuer = "https://accounts.sankrav.test:8443";
    private const string LocalAudience = "retail-web-local";
    private const string Origin = "https://retail.sankrav.test";
    private readonly ConcurrentDictionary<string, string> _subjects = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<Guid, string> _addresses = new();
    private readonly ConcurrentDictionary<string, IdentityResult> _codes = new();
    private readonly ConcurrentDictionary<Guid, InvitationStatus> _offers = new();
    private readonly ConcurrentDictionary<string, InvitationHandoff> _handoffs = new();
    private int _calls;

    internal bool LoseRegistrationReply { get; set; }
    internal ConcurrentQueue<RegisterInvitation> Registered { get; } = new();
    internal ConcurrentQueue<InvitationReference> Cancellations { get; } = new();
    public ConcurrentQueue<Signal> Signals { get; } = new();
    public Snapshot Snapshot { get; set; } = new([]);
    internal string Audience { get; set; } = LocalAudience;
    public bool VerifiedEmail { get; set; } = true;
    public bool Unavailable { get; set; }
    internal IdentityClientException? DeliveryRefusal { get; set; }
    public bool Active { get; set; } = true;
    public long Revision { get; set; } = 1;
    public long ContactVersion { get; set; } = 1;
    public TimeSpan StatusDelay { get; set; }
    internal AuthorizationRequest? LastAuthorization { get; private set; }
    public int StatusCalls => Volatile.Read(ref _calls);
    public bool ResumeCentralSession { get; set; }
    public string Sid { get; private set; } = "";
    public string Subject { get; private set; } = "";

    internal void AddVerifiedEmail(string primary, string secondary)
    {
        Assert.True(_subjects.TryAdd(secondary, _subjects[primary]));
        ContactVersion++;
    }

    public void ChangeEmail(string oldEmail, string newEmail)
    {
        Assert.True(_subjects.TryRemove(oldEmail, out var subject));
        Assert.True(_subjects.TryAdd(newEmail, subject));
        ContactVersion++;
    }

    public static async Task AssertDeniedAsync(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("access-denied", result.GetProperty("outcome").GetString());
        Assert.True(!result.TryGetProperty("session", out var session) || session.ValueKind == JsonValueKind.Null);
    }

    internal static string SubjectFor(string email) =>
        new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(email.Trim().ToLowerInvariant()))[..16]).ToString("D");

    internal void Reset()
    {
        _subjects.Clear();
        _offers.Clear();
        _addresses.Clear();
        _codes.Clear();
        _handoffs.Clear();
        Signals.Clear();
        Registered.Clear();
        Cancellations.Clear();
        LoseRegistrationReply = false;
        Snapshot = new([]);
        Unavailable = false;
        DeliveryRefusal = null;
        Active = VerifiedEmail = true;
        Revision = ContactVersion = 1;
        StatusDelay = TimeSpan.Zero;
        Audience = LocalAudience;
        LastAuthorization = null;
        ResumeCentralSession = false;
        Sid = Subject = "";
        _calls = 0;
    }

    public async Task<HttpResponseMessage> CompleteAsync(
        WebApplicationFactory<Program> factory, string name, string email, string? handoff = null, bool mfa = true)
    {
        using var browser = await BrowserAsync(factory);
        var (tabSecret, path) = await StartAsync(browser, name, email, handoff, mfa);
        await CallbackAsync(browser, path);
        return await browser.PostAsJsonAsync("/api/identity/complete", new { tabSecret });
    }

    internal static async Task<HttpClient> BrowserAsync(WebApplicationFactory<Program> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        var options = new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(Origin),
            AllowAutoRedirect = false,
        };
        var browser = AccountTestSession.BrowserFactories.TryGetValue(factory, out var create)
            ? create(options)
            : factory.CreateClient(options);
        browser.DefaultRequestHeaders.Add("Origin", Origin);
        var bootstrap = await browser.GetFromJsonAsync<JsonElement>("/api/identity/bootstrap");
        browser.DefaultRequestHeaders.Add("X-CSRF", bootstrap.GetProperty("csrf").GetString());
        return browser;
    }

    internal async Task<(string Secret, string Callback)> StartAsync(
        HttpClient browser, string name, string email, string? handoff = null, bool mfa = true, BrowserFlow flow = BrowserFlow.Web)
    {
        var tabSecret = RandomToken();
        var tabDigest = Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(tabSecret)));
        var returnPage = flow is BrowserFlow.Web or BrowserFlow.GuidedWeb ? "/login" : "/app-return";
        var requireMfa = flow is BrowserFlow.GuidedWeb or BrowserFlow.GuidedApp;
        var sharedDevice = flow == BrowserFlow.SharedApp;
        using var start = handoff == null
            ? await browser.PostAsJsonAsync("/api/identity/start", new { tabDigest, returnPage, sharedDevice, requireMfa })
            : await browser.PostAsJsonAsync("/api/identity/invitation", new { tabDigest, handoff });
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        var data = await start.Content.ReadFromJsonAsync<JsonElement>();
        var query = QueryHelpers.ParseQuery(new Uri(data.GetProperty("navigationUrl").GetString()!).Query);
        var code = RandomToken();
        var now = clock.GetUtcNow().ToUnixTimeSeconds();
        var subject = _subjects.GetOrAdd(email, SubjectFor);
        var sid = ResumeCentralSession ? Sid : RandomToken();
        Subject = subject;
        Sid = sid;
        // An invitation redeems with openid only. Use the address to pick a subject but return no profile.
        var result = new IdentityResult(Issuer, Audience, subject, sid, now, now + 300, query["nonce"].ToString(),
            now, mfa ? ["password", "totp", "mfa"] : ["password"], Revision);
        _codes[code] = handoff is null ? result with { Email = email, EmailVerified = VerifiedEmail, Name = name } : result;
        var path = $"/api/identity/callback?state={query["state"]}&iss={Uri.EscapeDataString(Issuer)}&code={code}";
        return (tabSecret, path);
    }

    internal static async Task CallbackAsync(HttpClient browser, string path)
    {
        using var callback = await browser.GetAsync(path);
        Assert.Equal(HttpStatusCode.SeeOther, callback.StatusCode);
        Assert.Equal("/login?complete=1", callback.Headers.Location?.OriginalString);
        Assert.True(callback.Headers.CacheControl?.NoStore);
    }

    public async Task<string> HandoffAsync(WebApplicationFactory<Program> factory, string email, Guid? invitationId = null)
    {
        ArgumentNullException.ThrowIfNull(factory);
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<InvitationDelivery>().RunAsync(CancellationToken.None);
        var status = Assert.Single(_offers.Values, o => o.Delivery != "Cancelled"
            && (invitationId == null || o.Offer.InvitationId == invitationId)
            && string.Equals(_addresses[o.ChallengeId], email, StringComparison.OrdinalIgnoreCase));
        var handoff = new InvitationHandoff(new InvitationLookup(status.Offer, status.ChallengeId), RandomToken());
        _handoffs[handoff.Token] = handoff;
        return handoff.Encode();
    }

    private static string RandomToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public Task<Uri> CreateAuthorizationAsync(AuthorizationRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        LastAuthorization = request;
        return Task.FromResult(new Uri($"{Issuer}/connect/authorize?state={request.State}&nonce={request.Nonce}"));
    }

    public Task<IdentityResult> RedeemAsync(CodeRedemption request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!_codes.TryRemove(request.Code, out var identity) || identity.Nonce != request.Nonce)
        {
            throw new IdentityClientException("invalid_token");
        }

        return Task.FromResult(identity);
    }

    public async Task<StatusCheck> CheckAsync(StatusRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Interlocked.Increment(ref _calls);
        if (StatusDelay > TimeSpan.Zero)
        {
            await Task.Delay(StatusDelay, cancellationToken);
        }

        CheckAvailability();
        var now = clock.GetUtcNow();
        var status = Active ? new Status(true, Revision, now.AddDays(14).ToUnixTimeSeconds(), ContactVersion) : new Status(false);
        return new StatusCheck(request.Items.Select(_ => status).ToArray(), now);
    }

    public Task<Receipt> SignalAsync(Signal request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Signals.Enqueue(request);
        CheckAvailability();
        CheckRefusal();
        return Task.FromResult(new Receipt(request.Id, true));
    }

    public Task<Receipt> TerminateAsync(Binding request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        CheckAvailability();
        CheckRefusal();
        return Task.FromResult(new Receipt(request.Sid, true));
    }

    public Task<Snapshot> ReadSnapshotAsync(SnapshotRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(Snapshot);

    public Task ApplyReceiptAsync(ApplicationReceipt request, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task<InvitationStatus> RegisterAsync(RegisterInvitation request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        CheckAvailability();
        var status = _offers.GetOrAdd(request.Offer.InvitationId, _ =>
            new InvitationStatus(request.Offer, Guid.NewGuid(), "Submitted", "***@example.test"));
        _addresses[status.ChallengeId] = request.Email;
        Registered.Enqueue(request);
        if (LoseRegistrationReply)
        {
            throw new TimeoutException();
        }

        return Task.FromResult(status);
    }

    public Task<InvitationStatus> CancelOfferAsync(InvitationReference offer, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(offer);
        CheckAvailability();
        Cancellations.Enqueue(offer);
        return Task.FromResult(_offers.AddOrUpdate(offer.InvitationId, new InvitationStatus(offer, offer.InvitationId, "Cancelled"),
            (_, previous) => previous with { Delivery = "Cancelled" }));
    }

    public Task<InvitationStatus> CancelAsync(InvitationLookup request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        return CancelOfferAsync(request.Offer, ct);
    }

    public Task<InvitationStatus> StatusAsync(InvitationLookup request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        CheckAvailability();
        return Task.FromResult(_offers[request.Offer.InvitationId]);
    }

    public Task<InvitationEvidence> ResolveAsync(ResolveInvitation request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        CheckAvailability();
        var lookup = request.Handoff.Invitation;
        if (!_handoffs.TryRemove(request.Handoff.Token, out var known) || known != request.Handoff
            || _offers[lookup.Offer.InvitationId].Delivery == "Cancelled"
            || !_subjects.TryGetValue(_addresses[lookup.ChallengeId], out var subject) || request.Subject != subject)
        {
            throw new IdentityClientException("invalid_proof", 409);
        }

        return Task.FromResult(new InvitationEvidence(lookup, Issuer, request.Subject, request.Sid, request.SecurityRevision,
            ContactVersion, clock.GetUtcNow().AddMinutes(1)));
    }

    private void CheckRefusal()
    {
        if (DeliveryRefusal is not null)
        {
            throw DeliveryRefusal;
        }
    }

    private void CheckAvailability()
    {
        if (Unavailable)
        {
            throw new IdentityClientException("unavailable", 503);
        }
    }
}
