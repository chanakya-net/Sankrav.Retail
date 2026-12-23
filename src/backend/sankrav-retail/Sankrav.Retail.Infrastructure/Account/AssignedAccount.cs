using Sankrav.Identity.Client;

namespace Sankrav.Retail.Infrastructure.Account;

// Each request and each worker scope keeps the generation that supplied all its clients and credentials.
internal sealed class AssignedAccount(IdentityRuntime runtime)
{
    private readonly Lock _gate = new();
    private IdentityRuntimeConnection? _pending;
    private (string Client, long Generation)? _reported;

    internal IdentityRuntimeConnection? Current =>
        runtime.Active is [var only] && AccountSettings.RetailClient(only.Product, only.ClientId) ? only : null;

    internal void SignedIn(IdentityRuntimeConnection connection)
    {
        lock (_gate)
        {
            if (_reported != (connection.ClientId, connection.Generation)
                && Current is { } active && active.ClientId == connection.ClientId && active.Generation == connection.Generation)
            {
                _pending = connection;
            }
        }
    }

    // The single worker retries outages independently of admission and never holds a database lock during the report.
    internal async Task ReportAsync(CancellationToken ct)
    {
        IdentityRuntimeConnection? pending;
        lock (_gate)
        {
            pending = _pending;
        }

        if (pending is null)
        {
            return;
        }

        try
        {
            await runtime.ReportSmokeAsync(pending, true, ct);
            lock (_gate)
            {
                _reported = (pending.ClientId, pending.Generation);
            }
        }
        catch (IdentityClientException ex) when (ex.Code == "stale_evidence")
        {
            // Only a new sign-in can prove a replacement registration.
        }

        lock (_gate)
        {
            if (_pending?.ClientId == pending.ClientId && _pending.Generation == pending.Generation)
            {
                _pending = null;
            }
        }
    }
}
