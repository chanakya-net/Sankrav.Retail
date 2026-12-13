namespace Sankrav.Retail.Admin.Application.Notifications;

public interface IBillingEmailDispatcher
{
    Task<bool> DeliverOneAsync(CancellationToken cancellationToken);
}
