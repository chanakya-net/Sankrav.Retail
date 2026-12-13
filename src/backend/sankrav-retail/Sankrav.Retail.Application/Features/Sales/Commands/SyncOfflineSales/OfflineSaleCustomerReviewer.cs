using ErrorOr;
using Sankrav.Retail.Application.Features.Customers.Services;
using Sankrav.Retail.Application.Features.Sales.Services;
using Sankrav.Retail.Domain.Entities;
using Sankrav.Retail.Domain.Interfaces.Repositories;

namespace Sankrav.Retail.Application.Features.Sales.Commands.SyncOfflineSales;

/// <summary>Resolves an offline invoice's customer and records the customer and credit-policy variances it shows.</summary>
public sealed class OfflineSaleCustomerReviewer(
    ICustomerResolver customerResolver,
    ICustomerLedgerEntryRepository customerLedgerEntryRepository)
{
    /// <summary>Resolves the invoice's customer and records how it differs from what the device captured.</summary>
    internal async Task<ErrorOr<Customer?>> ResolveCustomerAsync(
        OfflineSalePostingRequest request,
        List<string> warnings,
        List<ReconciliationIssue> pendingIssues,
        CancellationToken cancellationToken)
    {
        var sale = request.Sale;
        var customerRes = await customerResolver.ResolveAsync(
            request.ShopId,
            sale.CustomerId,
            sale.CustomerPhone,
            sale.DueAmount > 0,
            sale.PaymentMethod,
            cancellationToken);
        if (customerRes.IsError)
        {
            return customerRes;
        }

        OfflineSaleSyncHelpers.AddCustomerVarianceWarnings(
            request,
            sale,
            customerRes.Value,
            warnings,
            pendingIssues);
        return customerRes;
    }

    internal async Task ReviewCustomerCreditAsync(
        OfflineSalePostingRequest request,
        Customer customer,
        List<string> warnings,
        List<ReconciliationIssue> pendingIssues,
        CancellationToken cancellationToken)
    {
        var shopId = request.ShopId;
        var dueAmount = request.Sale.DueAmount;
        var exposure = await customerLedgerEntryRepository.GetCustomerBalanceAsync(shopId, customer.Id, cancellationToken);
        var credit = CustomerCreditPolicy.Evaluate(CustomerCreditState.Of(customer), exposure, dueAmount, null, null);
        if (credit.IsError)
        {
            OfflineSaleSyncHelpers.AddCreditPolicyViolation(
                request,
                customer,
                exposure,
                credit.FirstError,
                warnings,
                pendingIssues);
        }
    }
}
