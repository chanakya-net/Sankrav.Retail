using Sankrav.Retail.Application.Features.Sales.Services.Cancellations;
using Sankrav.Retail.Infrastructure.Options;
using Microsoft.Extensions.Options;
namespace Sankrav.Retail.Infrastructure.Services.Sales;

internal sealed class SaleCancellationRollout(IOptionsMonitor<SaleCancellationOptions> options) : ISaleCancellationRollout
{
    public bool IsPostingEnabled(Guid shopId) => options.CurrentValue.Enabled && options.CurrentValue.AllowedShopIds.Contains(shopId);
}
