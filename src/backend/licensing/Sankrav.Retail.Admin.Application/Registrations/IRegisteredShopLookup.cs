using ErrorOr;
using Sankrav.Retail.Admin.Application.AdminIdentities;

namespace Sankrav.Retail.Admin.Application.Registrations;

/// <summary>Searches registered shops for a provider session whose live grant includes registration read.</summary>
public interface IRegisteredShopLookup
{
    Task<ErrorOr<RegisteredShopPage>> ReadAsync(AdminSessionCaller caller, RegisteredShopRequest? request, CancellationToken ct);
}
