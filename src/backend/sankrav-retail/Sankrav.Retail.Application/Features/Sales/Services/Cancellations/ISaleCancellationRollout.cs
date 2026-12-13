namespace Sankrav.Retail.Application.Features.Sales.Services.Cancellations;

public interface ISaleCancellationRollout
{
    bool IsPostingEnabled(Guid shopId);
}
