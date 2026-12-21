using Sankrav.Retail.Application.Features.Auth.Account;
using Sankrav.Retail.Application.Features.Auth.DTOs;
using Microsoft.Extensions.Options;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;
using Sankrav.Retail.Infrastructure.Data;
using Sankrav.Identity.Client;
using Sankrav.Identity.Contracts;

namespace Sankrav.Retail.Infrastructure.Account;

internal sealed class AccountCheck(
    IOptions<IdentityClientOptions> options, AccountSettings settings,
    IProductIdentityClient client, TimeProvider clock, AccountInbox inbox)
{
    internal async Task<CheckedAccount> CheckAsync(IdentityResult id, CancellationToken ct, bool joining = false)
    {
        if (settings.AdmissionPaused || (joining && !await inbox.ReadyForGrantAsync(client, ct)))
        {
            return new(null, Outcome.Unavailable);
        }

        if (id.Iss != options.Value.Issuer || id.Aud != options.Value.ClientId || id.Exp <= clock.GetUtcNow().ToUnixTimeSeconds())
        {
            return new(null, Outcome.Restart);
        }

        if (id.EmailVerified != true || string.IsNullOrWhiteSpace(id.Email) || id.Email.Length > 254)
        {
            return new(null, new Outcome("email-needed"));
        }

        try
        {
            var status = await ProviderCall.CheckAsync(client, new Binding(id.Sub, id.Sid), id.SecurityRevision, clock, ct);
            return status is null ? new(null, Outcome.Denied) : new(new AdmissionProof(id, status), null);
        }
        catch (AccountUnavailableException)
        {
            return new(null, Outcome.Unavailable);
        }
    }
}
