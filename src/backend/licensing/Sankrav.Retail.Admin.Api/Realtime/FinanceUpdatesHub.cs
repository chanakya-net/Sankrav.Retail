using ErrorOr;
using Sankrav.Retail.Admin.Api.AdminIdentities;
using Sankrav.Retail.Admin.Application.AdminIdentities;
using Sankrav.Retail.Admin.Application.Reporting;

namespace Sankrav.Retail.Admin.Api.Realtime;

internal sealed class FinanceUpdatesHub(AdminSignInHttp http, IServiceScopeFactory scopes) : AdminLiveHub(http, scopes)
{
    protected override Task<ErrorOr<long>> ReadRevisionAsync(IServiceProvider services, AdminSessionCaller caller, CancellationToken ct) =>
        services.GetRequiredService<FinanceRevisionOperation>().FinanceRevisionAsync(caller, ct);
}
