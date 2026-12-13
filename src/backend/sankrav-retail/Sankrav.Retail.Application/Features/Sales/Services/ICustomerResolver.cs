using ErrorOr;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Enums;

namespace Sankrav.Retail.Application.Features.Sales.Services;

public interface ICustomerResolver
{
    Task<ErrorOr<Customer?>> ResolveAsync(
        Guid shopId,
        Guid? customerId,
        string? customerPhone,
        bool hasDueAmount,
        PaymentMethod paymentMethod,
        CancellationToken cancellationToken);
}
