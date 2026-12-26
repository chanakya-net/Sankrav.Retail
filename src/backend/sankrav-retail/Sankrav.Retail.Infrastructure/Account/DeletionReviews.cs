using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sankrav.Identity.Client;
using Sankrav.Identity.Contracts;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Retail.Infrastructure.Licensing;
using Sankrav.Retail.Shared.Contracts.V1;
using Sankrav.Retail.Shared.Web.Delivery;

namespace Sankrav.Retail.Infrastructure.Account;

internal sealed class DeletionReviews(
    ApplicationDbContext db,
    MerchantEntitlementTransport transport,
    IHttpClientFactory clients,
    IOptions<IdentityClientOptions> options,
    IIdentityCredentialSource credentials,
    TimeProvider clock)
{
    private sealed record Pending(
        string CaseId, string Subject, Guid? UserId, string? Status, long Revision, long Sent, int DeliveryAttempts);

    // Raw SQL reason: Page due reviews joined to account links and defer the next ownership check.
    public async Task RunAsync(CancellationToken ct)
    {
        var issuer = options.Value.Issuer;
        var now = clock.GetUtcNow();
        var pending = await db.Database.SqlQuery<Pending>($"""
            SELECT r.case_id,r.subject,l.user_id,r.status,r.revision,r.sent,r.delivery_attempts FROM account_reviews r
            LEFT JOIN account_links l ON l.issuer=r.issuer AND l.subject=r.subject
            WHERE r.issuer={issuer} AND NOT r.delivery_parked AND r.due<={now} AND (l.retired IS NOT TRUE)
            ORDER BY r.due LIMIT 8
            """).ToListAsync(ct);
        foreach (var item in pending)
        {
            var claimed = await db.Database.ExecuteSqlAsync($"""
                UPDATE account_reviews SET due={now.AddSeconds(30)} WHERE issuer={issuer} AND case_id={item.CaseId}
                    AND due<={now} AND NOT delivery_parked AND revision={item.Revision}
                """, ct);
            if (claimed != 1)
            {
                continue;
            }
            try
            {
                await RespondAsync(item, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested
                && (ProviderCall.Transient(ex) || ProviderCall.Permanent(ex) || ex is JsonException))
            {
                AccountMetrics.Pending.Record(1, new KeyValuePair<string, object?>("kind", "review"));
            }
        }
    }

    // Raw SQL reason: Persist review revisions and schedule retries only for the current unsent revision.
    private async Task RespondAsync(Pending item, CancellationToken ct)
    {
        var status = "Ready";
        if (item.UserId is { } actor)
        {
            var shop = await db.ShopMemberships.AnyAsync(m => m.UserId == actor && m.Role == ShopRole.Owner
                && m.Status == MembershipStatus.Active && !db.ShopMemberships.Any(other => other.ShopId == m.ShopId
                    && other.UserId != actor && other.Role == ShopRole.Owner && other.Status == MembershipStatus.Active), ct);
            if (shop || await OwnsBillingAsync(actor, ct))
            {
                status = "Blocked";
            }
        }

        var revision = item.Revision;
        var issuer = options.Value.Issuer;
        if (item.Status != status)
        {
            revision++;
            var changed = await db.Database.ExecuteSqlAsync($"""
                UPDATE account_reviews SET status={status},revision={revision},delivery_attempts=0
                WHERE issuer={issuer} AND case_id={item.CaseId} AND revision={item.Revision}
                """, ct);
            if (changed != 1)
            {
                return;
            }
        }
        else if (item.Sent == revision)
        {
            return;
        }

        var attempts = revision == item.Revision ? item.DeliveryAttempts : 0;
        try
        {
            await SendAsync(item, revision, status, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested
            && (ProviderCall.Transient(ex) || ProviderCall.Permanent(ex) || ex is JsonException))
        {
            var parked = attempts >= 11 || ex is IdentityClientException { StatusCode: 409 };
            var due = Retry.Next(clock.GetUtcNow(), attempts, ex).AddMilliseconds(Random.Shared.Next(250));
            await db.Database.ExecuteSqlAsync($"""
                UPDATE account_reviews SET delivery_attempts=delivery_attempts+1,delivery_parked={parked},
                    due=CASE WHEN {parked} THEN 'infinity' ELSE greatest(due,{due}) END
                WHERE issuer={issuer} AND case_id={item.CaseId} AND revision={revision} AND sent<revision
                    AND delivery_attempts={attempts}
                """, ct);
            AccountMetrics.Pending.Record(1, new KeyValuePair<string, object?>("kind", parked ? "review_parked" : "review"));
        }
    }

    // Raw SQL reason: Acknowledge only the matching review revision so a late receipt cannot mark a newer revision sent.
    private async Task SendAsync(Pending item, long revision, string status, CancellationToken ct)
    {
        var issuer = options.Value.Issuer;
        // The published SDK exposes only the unversioned signal. Use its existing contract,
        // no-redirect transport and scoped signal credential for the versioned review endpoint.
        var id = FormattableString.Invariant($"retail-{item.CaseId}-{revision}");
        var body = new ProductReviewResponse(id, item.Subject, item.CaseId, status, revision);
        using var message = new HttpRequestMessage(HttpMethod.Post, issuer + "/api/v2/review-responses");
        var secret = await credentials.GetAsync(options.Value.CredentialReferences.Signals, ct);
        message.Headers.Add("X-Sankrav-Product", options.Value.Product);
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);
        message.Content = JsonContent.Create(body, ContractJson.Default.ProductReviewResponse);
        using var http = clients.CreateClient("SankravIdentity");
        http.MaxResponseContentBufferSize = 4096;
        using var response = await http.SendAsync(message, ct);
        if (!response.IsSuccessStatusCode)
        {
            var retry = response.Headers.RetryAfter;
            var delay = retry?.Delta ?? retry?.Date - (response.Headers.Date ?? clock.GetUtcNow());
            throw new IdentityClientException("unavailable", (int)response.StatusCode)
            {
                RetryAfterSeconds = delay.HasValue ? (int)Math.Clamp(Math.Ceiling(delay.Value.TotalSeconds), 1, 3600) : null,
            };
        }
        var receipt = await response.Content.ReadFromJsonAsync(ContractJson.Default.Receipt, ct);
        if (receipt is { Committed: true } && receipt.Id == id)
        {
            await db.Database.ExecuteSqlAsync($"""
                UPDATE account_reviews SET sent={revision},delivery_attempts=0,delivery_parked=false
                WHERE issuer={issuer} AND case_id={item.CaseId} AND revision={revision}
                """, ct);
            return;
        }
        throw new IdentityClientException("missing_receipt");
    }

    private async Task<bool> OwnsBillingAsync(Guid actor, CancellationToken ct)
    {
        var origin = transport.Origin ?? throw new HttpRequestException();
        var body = JsonSerializer.SerializeToUtf8Bytes(new AccountOwnershipV1(actor), EntitlementSnapshotsV1.Json);
        var proof = await transport.SignAsync(AccountOwnershipV1.Path, body, ct) ?? throw new HttpRequestException();
        using var client = clients.CreateClient(LeasedHttpDeliveryPump.ClientName);
        using var response = await LeasedHttpDeliveryPump.PostAsync(client, origin, AccountOwnershipV1.Path, body, proof, ct);
        response.EnsureSuccessStatusCode();
        await response.Content.LoadIntoBufferAsync(1024, ct);
        var answer = await response.Content.ReadFromJsonAsync<AccountOwnershipResultV1>(EntitlementSnapshotsV1.Json, ct);
        return answer?.MerchantUserId == actor && answer.IsOwner is bool owns ? owns : throw new HttpRequestException();
    }
}
